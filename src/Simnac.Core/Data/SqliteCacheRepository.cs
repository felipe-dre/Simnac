using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Data;

/// <summary>
/// Implementação da Camada 2 — Cache local e gestão de lotes/filas em SQLite.
/// Mantém todas as colunas de CNPJ como TEXT para preservar zeros à esquerda e formato alfanumérico.
/// </summary>
public sealed class SqliteCacheRepository : ICacheRepository
{
    private const int TamanhoBlocoConsulta = 500;
    private readonly string _connectionString;

    public SqliteCacheRepository(string? caminhoBanco = null)
    {
        string dbPath = string.IsNullOrWhiteSpace(caminhoBanco)
            ? SimnacStoragePaths.ObterCaminhoBancoCache()
            : caminhoBanco;

        string? diretorio = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrWhiteSpace(diretorio))
        {
            Directory.CreateDirectory(diretorio);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public async Task InicializarAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS empresas_cache (
    cnpj_completo TEXT PRIMARY KEY,
    cnpj_basico TEXT NOT NULL,
    razao_social TEXT NULL,
    status_simples INTEGER NOT NULL,
    status_ibs_cbs INTEGER NOT NULL,
    origem INTEGER NOT NULL,
    ultima_verificacao_utc TEXT NOT NULL,
    observacao TEXT NULL,
    detalhes_json TEXT NULL
);

CREATE INDEX IF NOT EXISTS idx_empresas_cache_basico ON empresas_cache (cnpj_basico);
CREATE INDEX IF NOT EXISTS idx_empresas_cache_verificacao ON empresas_cache (ultima_verificacao_utc);

CREATE TABLE IF NOT EXISTS lotes (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    nome_arquivo_origem TEXT NOT NULL,
    criado_em_utc TEXT NOT NULL,
    total_importados INTEGER NOT NULL,
    total_descartados_offline INTEGER NOT NULL,
    total_atendidos_cache INTEGER NOT NULL,
    total_enfileirados_web INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS itens_fila (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    lote_id INTEGER NOT NULL,
    cnpj_completo TEXT NOT NULL,
    cnpj_basico TEXT NOT NULL,
    razao_social TEXT NULL,
    status_fila INTEGER NOT NULL,
    status_simples INTEGER NOT NULL,
    status_ibs_cbs INTEGER NOT NULL,
    tentativas INTEGER NOT NULL DEFAULT 0,
    mensagem_erro TEXT NULL,
    atualizado_em_utc TEXT NOT NULL,
    detalhes_json TEXT NULL,
    FOREIGN KEY (lote_id) REFERENCES lotes(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_itens_fila_lote_status ON itens_fila (lote_id, status_fila);
CREATE INDEX IF NOT EXISTS idx_itens_fila_cnpj ON itens_fila (cnpj_completo);

CREATE TABLE IF NOT EXISTS base_rfb_versoes (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    competencia TEXT NOT NULL,
    pasta_origem TEXT NOT NULL,
    fonte INTEGER NOT NULL,
    baixado_em_utc TEXT NOT NULL,
    tamanho_bytes INTEGER NOT NULL,
    caminho_arquivo TEXT NOT NULL,
    total_registros INTEGER NULL
);

CREATE INDEX IF NOT EXISTS idx_base_rfb_versoes_baixado ON base_rfb_versoes (baixado_em_utc DESC);

CREATE TABLE IF NOT EXISTS sync_arquivos_importados (
    nome_arquivo TEXT PRIMARY KEY,
    tamanho_bytes INTEGER NOT NULL,
    importado_em_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS sync_publicacao_pendente (
    pasta_equipe TEXT NOT NULL,
    cnpj_completo TEXT NOT NULL,
    registro_json TEXT NOT NULL,
    criado_em_utc TEXT NOT NULL,
    PRIMARY KEY (pasta_equipe, cnpj_completo)
);";

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        // Migração segura para bancos SQLite já criados em versões anteriores sem a coluna detalhes_json.
        await GarantirColunaExisteAsync(connection, "empresas_cache", "detalhes_json", "TEXT NULL", cancellationToken);
        await GarantirColunaExisteAsync(connection, "itens_fila", "detalhes_json", "TEXT NULL", cancellationToken);
        await GarantirColunaExisteAsync(connection, "base_rfb_versoes", "total_registros", "INTEGER NULL", cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, RegistroCacheEmpresa>> ObterCachePorCnpjsAsync(
        IEnumerable<string> cnpjsCompletos,
        CancellationToken cancellationToken = default)
    {
        List<string> chaves = cnpjsCompletos
            .Select(CnpjNormalizer.Normalizar)
            .Where(c => c.Length == CnpjNormalizer.TamanhoCnpjCompleto)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var resultado = new Dictionary<string, RegistroCacheEmpresa>(StringComparer.Ordinal);
        if (chaves.Count == 0)
        {
            return resultado;
        }

        await using var connection = await AbrirConexaoAsync(cancellationToken);

        for (int offset = 0; offset < chaves.Count; offset += TamanhoBlocoConsulta)
        {
            List<string> bloco = chaves.Skip(offset).Take(TamanhoBlocoConsulta).ToList();
            string placeholders = string.Join(", ", bloco.Select((_, i) => $"$p{i}"));

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
SELECT cnpj_completo, cnpj_basico, razao_social, status_simples, status_ibs_cbs, origem, ultima_verificacao_utc, observacao, detalhes_json
FROM empresas_cache
WHERE cnpj_completo IN ({placeholders});";

            for (int i = 0; i < bloco.Count; i++)
            {
                cmd.Parameters.AddWithValue($"$p{i}", bloco[i]);
            }

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                RegistroCacheEmpresa item = LerRegistroCache(reader);
                resultado[item.CnpjCompleto] = item;
            }
        }

        return resultado;
    }

    public async Task<IReadOnlyList<RegistroCacheEmpresa>> ListarCacheAsync(
        string? filtroTexto = null,
        int limite = 500,
        CancellationToken cancellationToken = default)
    {
        var lista = new List<RegistroCacheEmpresa>();
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();

        if (string.IsNullOrWhiteSpace(filtroTexto))
        {
            cmd.CommandText = @"
SELECT cnpj_completo, cnpj_basico, razao_social, status_simples, status_ibs_cbs, origem, ultima_verificacao_utc, observacao, detalhes_json
FROM empresas_cache
ORDER BY ultima_verificacao_utc DESC
LIMIT $limite;";
        }
        else
        {
            cmd.CommandText = @"
SELECT cnpj_completo, cnpj_basico, razao_social, status_simples, status_ibs_cbs, origem, ultima_verificacao_utc, observacao, detalhes_json
FROM empresas_cache
WHERE cnpj_completo LIKE $filtro OR cnpj_basico LIKE $filtro OR COALESCE(razao_social, '') LIKE $filtro
ORDER BY ultima_verificacao_utc DESC
LIMIT $limite;";
            cmd.Parameters.AddWithValue("$filtro", $"%{filtroTexto.Trim()}%");
        }

        cmd.Parameters.AddWithValue("$limite", Math.Max(1, limite));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            lista.Add(LerRegistroCache(reader));
        }

        return lista;
    }

    public async Task SalvarCacheEmLoteAsync(
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = @"
INSERT INTO empresas_cache (
    cnpj_completo, cnpj_basico, razao_social, status_simples, status_ibs_cbs, origem, ultima_verificacao_utc, observacao, detalhes_json
) VALUES (
    $cnpj_completo, $cnpj_basico, $razao_social, $status_simples, $status_ibs_cbs, $origem, $ultima_verificacao_utc, $observacao, $detalhes_json
)
ON CONFLICT(cnpj_completo) DO UPDATE SET
    cnpj_basico = excluded.cnpj_basico,
    razao_social = COALESCE(excluded.razao_social, empresas_cache.razao_social),
    status_simples = excluded.status_simples,
    status_ibs_cbs = excluded.status_ibs_cbs,
    origem = excluded.origem,
    ultima_verificacao_utc = excluded.ultima_verificacao_utc,
    observacao = excluded.observacao,
    detalhes_json = COALESCE(excluded.detalhes_json, empresas_cache.detalhes_json);";

        SqliteParameter pCnpj = cmd.Parameters.Add("$cnpj_completo", SqliteType.Text);
        SqliteParameter pBasico = cmd.Parameters.Add("$cnpj_basico", SqliteType.Text);
        SqliteParameter pRazao = cmd.Parameters.Add("$razao_social", SqliteType.Text);
        SqliteParameter pSimples = cmd.Parameters.Add("$status_simples", SqliteType.Integer);
        SqliteParameter pIbs = cmd.Parameters.Add("$status_ibs_cbs", SqliteType.Integer);
        SqliteParameter pOrigem = cmd.Parameters.Add("$origem", SqliteType.Integer);
        SqliteParameter pData = cmd.Parameters.Add("$ultima_verificacao_utc", SqliteType.Text);
        SqliteParameter pObs = cmd.Parameters.Add("$observacao", SqliteType.Text);
        SqliteParameter pDetalhes = cmd.Parameters.Add("$detalhes_json", SqliteType.Text);

        foreach (RegistroCacheEmpresa registro in registros)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pCnpj.Value = registro.CnpjCompleto;
            pBasico.Value = registro.CnpjBasico;
            pRazao.Value = (object?)registro.RazaoSocial ?? DBNull.Value;
            pSimples.Value = (int)registro.StatusSimples;
            pIbs.Value = (int)registro.StatusIbsCbs;
            pOrigem.Value = (int)registro.Origem;
            pData.Value = registro.UltimaVerificacaoUtc.ToString("O", CultureInfo.InvariantCulture);
            pObs.Value = (object?)registro.Observacao ?? DBNull.Value;
            pDetalhes.Value = (object?)DetalhesConsultaPortal.SerializarJson(registro.Detalhes) ?? DBNull.Value;

            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<int> MesclarCacheMaisRecenteAsync(
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        // Last-Write-Wins: só sobrescreve o CNPJ local se o registro recebido tiver data de verificação igual ou mais recente.
        cmd.CommandText = @"
INSERT INTO empresas_cache (
    cnpj_completo, cnpj_basico, razao_social, status_simples, status_ibs_cbs, origem, ultima_verificacao_utc, observacao, detalhes_json
) VALUES (
    $cnpj_completo, $cnpj_basico, $razao_social, $status_simples, $status_ibs_cbs, $origem, $ultima_verificacao_utc, $observacao, $detalhes_json
)
ON CONFLICT(cnpj_completo) DO UPDATE SET
    cnpj_basico = excluded.cnpj_basico,
    razao_social = COALESCE(excluded.razao_social, empresas_cache.razao_social),
    status_simples = excluded.status_simples,
    status_ibs_cbs = excluded.status_ibs_cbs,
    origem = excluded.origem,
    ultima_verificacao_utc = excluded.ultima_verificacao_utc,
    observacao = excluded.observacao,
    detalhes_json = COALESCE(excluded.detalhes_json, empresas_cache.detalhes_json)
WHERE excluded.ultima_verificacao_utc >= empresas_cache.ultima_verificacao_utc;";

        SqliteParameter pCnpj = cmd.Parameters.Add("$cnpj_completo", SqliteType.Text);
        SqliteParameter pBasico = cmd.Parameters.Add("$cnpj_basico", SqliteType.Text);
        SqliteParameter pRazao = cmd.Parameters.Add("$razao_social", SqliteType.Text);
        SqliteParameter pSimples = cmd.Parameters.Add("$status_simples", SqliteType.Integer);
        SqliteParameter pIbs = cmd.Parameters.Add("$status_ibs_cbs", SqliteType.Integer);
        SqliteParameter pOrigem = cmd.Parameters.Add("$origem", SqliteType.Integer);
        SqliteParameter pData = cmd.Parameters.Add("$ultima_verificacao_utc", SqliteType.Text);
        SqliteParameter pObs = cmd.Parameters.Add("$observacao", SqliteType.Text);
        SqliteParameter pDetalhes = cmd.Parameters.Add("$detalhes_json", SqliteType.Text);

        int afetados = 0;
        foreach (RegistroCacheEmpresa registro in registros)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pCnpj.Value = registro.CnpjCompleto;
            pBasico.Value = registro.CnpjBasico;
            pRazao.Value = (object?)registro.RazaoSocial ?? DBNull.Value;
            pSimples.Value = (int)registro.StatusSimples;
            pIbs.Value = (int)registro.StatusIbsCbs;
            pOrigem.Value = (int)registro.Origem;
            pData.Value = registro.UltimaVerificacaoUtc.ToString("O", CultureInfo.InvariantCulture);
            pObs.Value = (object?)registro.Observacao ?? DBNull.Value;
            pDetalhes.Value = (object?)DetalhesConsultaPortal.SerializarJson(registro.Detalhes) ?? DBNull.Value;

            afetados += await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return afetados;
    }

    public async Task<bool> ArquivoSyncJaImportadoAsync(
        string nomeArquivo,
        long tamanhoBytes,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT tamanho_bytes FROM sync_arquivos_importados WHERE nome_arquivo = $nome;";
        cmd.Parameters.AddWithValue("$nome", nomeArquivo);

        object? scalar = await cmd.ExecuteScalarAsync(cancellationToken);
        return scalar is not null && Convert.ToInt64(scalar, CultureInfo.InvariantCulture) == tamanhoBytes;
    }

    public async Task RegistrarArquivoSyncImportadoAsync(
        string nomeArquivo,
        long tamanhoBytes,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO sync_arquivos_importados (nome_arquivo, tamanho_bytes, importado_em_utc)
VALUES ($nome, $tamanho, $data)
ON CONFLICT(nome_arquivo) DO UPDATE SET
    tamanho_bytes = excluded.tamanho_bytes,
    importado_em_utc = excluded.importado_em_utc;";

        cmd.Parameters.AddWithValue("$nome", nomeArquivo);
        cmd.Parameters.AddWithValue("$tamanho", tamanhoBytes);
        cmd.Parameters.AddWithValue("$data", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task EnfileirarPublicacaoPendenteAsync(
        string pastaEquipe,
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaEquipe))
        {
            return;
        }

        string chavePasta = pastaEquipe.Trim();
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = @"
INSERT INTO sync_publicacao_pendente (pasta_equipe, cnpj_completo, registro_json, criado_em_utc)
VALUES ($pasta, $cnpj, $json, $data)
ON CONFLICT(pasta_equipe, cnpj_completo) DO UPDATE SET
    registro_json = excluded.registro_json,
    criado_em_utc = excluded.criado_em_utc;";

        SqliteParameter pPasta = cmd.Parameters.Add("$pasta", SqliteType.Text);
        SqliteParameter pCnpj = cmd.Parameters.Add("$cnpj", SqliteType.Text);
        SqliteParameter pJson = cmd.Parameters.Add("$json", SqliteType.Text);
        SqliteParameter pData = cmd.Parameters.Add("$data", SqliteType.Text);
        string agora = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        foreach (RegistroCacheEmpresa reg in registros)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pPasta.Value = chavePasta;
            pCnpj.Value = reg.CnpjCompleto;
            pJson.Value = JsonSerializer.Serialize(reg);
            pData.Value = agora;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RegistroCacheEmpresa>> ListarPublicacoesPendentesAsync(
        string pastaEquipe,
        CancellationToken cancellationToken = default)
    {
        var lista = new List<RegistroCacheEmpresa>();
        if (string.IsNullOrWhiteSpace(pastaEquipe))
        {
            return lista;
        }

        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT registro_json
FROM sync_publicacao_pendente
WHERE pasta_equipe = $pasta
ORDER BY criado_em_utc ASC;";
        cmd.Parameters.AddWithValue("$pasta", pastaEquipe.Trim());

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            try
            {
                RegistroCacheEmpresa? reg = JsonSerializer.Deserialize<RegistroCacheEmpresa>(reader.GetString(0));
                if (reg is not null)
                {
                    lista.Add(reg);
                }
            }
            catch
            {
                // Ignora registro corrompido na fila local.
            }
        }

        return lista;
    }

    public async Task RemoverPublicacoesPendentesAsync(
        string pastaEquipe,
        IEnumerable<string> cnpjsCompletos,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaEquipe))
        {
            return;
        }

        List<string> lista = cnpjsCompletos.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).ToList();
        if (lista.Count == 0)
        {
            return;
        }

        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "DELETE FROM sync_publicacao_pendente WHERE pasta_equipe = $pasta AND cnpj_completo = $cnpj;";

        SqliteParameter pPasta = cmd.Parameters.Add("$pasta", SqliteType.Text);
        SqliteParameter pCnpj = cmd.Parameters.Add("$cnpj", SqliteType.Text);
        string chavePasta = pastaEquipe.Trim();

        foreach (string cnpj in lista)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pPasta.Value = chavePasta;
            pCnpj.Value = cnpj;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<long> CriarLoteComItensAsync(
        LoteProcessamento lote,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        long loteId;
        await using (var loteCmd = connection.CreateCommand())
        {
            loteCmd.Transaction = transaction;
            loteCmd.CommandText = @"
INSERT INTO lotes (
    nome_arquivo_origem, criado_em_utc, total_importados, total_descartados_offline, total_atendidos_cache, total_enfileirados_web
) VALUES (
    $nome, $criado, $importados, $descartados, $cache, $web
);
SELECT last_insert_rowid();";

            loteCmd.Parameters.AddWithValue("$nome", lote.NomeArquivoOrigem);
            loteCmd.Parameters.AddWithValue("$criado", lote.CriadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
            loteCmd.Parameters.AddWithValue("$importados", lote.TotalImportados);
            loteCmd.Parameters.AddWithValue("$descartados", lote.TotalDescartadosOffline);
            loteCmd.Parameters.AddWithValue("$cache", lote.TotalAtendidosPeloCache);
            loteCmd.Parameters.AddWithValue("$web", lote.TotalEnfileiradosWeb);

            loteId = Convert.ToInt64(await loteCmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        }

        await using (var itemCmd = connection.CreateCommand())
        {
            itemCmd.Transaction = transaction;
            itemCmd.CommandText = @"
INSERT INTO itens_fila (
    lote_id, cnpj_completo, cnpj_basico, razao_social, status_fila, status_simples, status_ibs_cbs, tentativas, mensagem_erro, atualizado_em_utc, detalhes_json
) VALUES (
    $lote_id, $cnpj, $basico, $razao, $status_fila, $status_simples, $status_ibs, $tentativas, $erro, $atualizado, $detalhes_json
);";

            SqliteParameter pLote = itemCmd.Parameters.Add("$lote_id", SqliteType.Integer);
            SqliteParameter pCnpj = itemCmd.Parameters.Add("$cnpj", SqliteType.Text);
            SqliteParameter pBasico = itemCmd.Parameters.Add("$basico", SqliteType.Text);
            SqliteParameter pRazao = itemCmd.Parameters.Add("$razao", SqliteType.Text);
            SqliteParameter pStatusFila = itemCmd.Parameters.Add("$status_fila", SqliteType.Integer);
            SqliteParameter pStatusSimples = itemCmd.Parameters.Add("$status_simples", SqliteType.Integer);
            SqliteParameter pStatusIbs = itemCmd.Parameters.Add("$status_ibs", SqliteType.Integer);
            SqliteParameter pTentativas = itemCmd.Parameters.Add("$tentativas", SqliteType.Integer);
            SqliteParameter pErro = itemCmd.Parameters.Add("$erro", SqliteType.Text);
            SqliteParameter pAtualizado = itemCmd.Parameters.Add("$atualizado", SqliteType.Text);
            SqliteParameter pDetalhesItem = itemCmd.Parameters.Add("$detalhes_json", SqliteType.Text);

            foreach (ItemFilaConsulta item in itens)
            {
                cancellationToken.ThrowIfCancellationRequested();
                pLote.Value = loteId;
                pCnpj.Value = item.CnpjCompleto;
                pBasico.Value = item.CnpjBasico;
                pRazao.Value = (object?)item.RazaoSocial ?? DBNull.Value;
                pStatusFila.Value = (int)item.StatusFila;
                pStatusSimples.Value = (int)item.StatusSimples;
                pStatusIbs.Value = (int)item.StatusIbsCbs;
                pTentativas.Value = item.Tentativas;
                pErro.Value = (object?)item.MensagemErro ?? DBNull.Value;
                pAtualizado.Value = item.AtualizadoEmUtc.ToString("O", CultureInfo.InvariantCulture);
                pDetalhesItem.Value = (object?)DetalhesConsultaPortal.SerializarJson(item.Detalhes) ?? DBNull.Value;

                await itemCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return loteId;
    }

    public async Task<IReadOnlyList<LoteProcessamento>> ListarLotesRecentesAsync(
        int limite = 20,
        CancellationToken cancellationToken = default)
    {
        var lotes = new List<LoteProcessamento>();
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT id, nome_arquivo_origem, criado_em_utc, total_importados, total_descartados_offline, total_atendidos_cache, total_enfileirados_web
FROM lotes
ORDER BY id DESC
LIMIT $limite;";
        cmd.Parameters.AddWithValue("$limite", Math.Max(1, limite));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            lotes.Add(new LoteProcessamento(
                Id: reader.GetInt64(0),
                NomeArquivoOrigem: reader.GetString(1),
                CriadoEmUtc: DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                TotalImportados: reader.GetInt32(3),
                TotalDescartadosOffline: reader.GetInt32(4),
                TotalAtendidosPeloCache: reader.GetInt32(5),
                TotalEnfileiradosWeb: reader.GetInt32(6)));
        }

        return lotes;
    }

    public async Task<IReadOnlyList<ItemFilaConsulta>> ListarItensFilaPorLoteAsync(
        long loteId,
        StatusItemFila? filtroStatus = null,
        CancellationToken cancellationToken = default)
    {
        var itens = new List<ItemFilaConsulta>();
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();

        if (filtroStatus.HasValue)
        {
            cmd.CommandText = @"
SELECT id, lote_id, cnpj_completo, cnpj_basico, razao_social, status_fila, status_simples, status_ibs_cbs, tentativas, mensagem_erro, atualizado_em_utc, detalhes_json
FROM itens_fila
WHERE lote_id = $lote_id AND status_fila = $status
ORDER BY id ASC;";
            cmd.Parameters.AddWithValue("$status", (int)filtroStatus.Value);
        }
        else
        {
            cmd.CommandText = @"
SELECT id, lote_id, cnpj_completo, cnpj_basico, razao_social, status_fila, status_simples, status_ibs_cbs, tentativas, mensagem_erro, atualizado_em_utc, detalhes_json
FROM itens_fila
WHERE lote_id = $lote_id
ORDER BY id ASC;";
        }

        cmd.Parameters.AddWithValue("$lote_id", loteId);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            itens.Add(new ItemFilaConsulta(
                Id: reader.GetInt64(0),
                LoteId: reader.GetInt64(1),
                CnpjCompleto: reader.GetString(2),
                CnpjBasico: reader.GetString(3),
                RazaoSocial: reader.IsDBNull(4) ? null : reader.GetString(4),
                StatusFila: (StatusItemFila)reader.GetInt32(5),
                StatusSimples: (StatusSimplesNacional)reader.GetInt32(6),
                StatusIbsCbs: (StatusRegimeIbsCbs)reader.GetInt32(7),
                Tentativas: reader.GetInt32(8),
                MensagemErro: reader.IsDBNull(9) ? null : reader.GetString(9),
                AtualizadoEmUtc: DateTimeOffset.Parse(reader.GetString(10), CultureInfo.InvariantCulture),
                Detalhes: reader.IsDBNull(11) ? null : DetalhesConsultaPortal.DesserializarJson(reader.GetString(11))));
        }

        return itens;
    }

    public async Task AtualizarItemFilaAsync(
        long itemId,
        StatusItemFila novoStatus,
        StatusSimplesNacional statusSimples,
        StatusRegimeIbsCbs statusIbsCbs,
        int tentativas,
        string? mensagemErro,
        CancellationToken cancellationToken = default,
        DetalhesConsultaPortal? detalhes = null)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE itens_fila
SET status_fila = $status_fila,
    status_simples = $status_simples,
    status_ibs_cbs = $status_ibs,
    tentativas = $tentativas,
    mensagem_erro = $erro,
    atualizado_em_utc = $atualizado,
    detalhes_json = COALESCE($detalhes_json, detalhes_json)
WHERE id = $id;";

        cmd.Parameters.AddWithValue("$id", itemId);
        cmd.Parameters.AddWithValue("$status_fila", (int)novoStatus);
        cmd.Parameters.AddWithValue("$status_simples", (int)statusSimples);
        cmd.Parameters.AddWithValue("$status_ibs", (int)statusIbsCbs);
        cmd.Parameters.AddWithValue("$tentativas", tentativas);
        cmd.Parameters.AddWithValue("$erro", (object?)mensagemErro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$atualizado", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$detalhes_json", (object?)DetalhesConsultaPortal.SerializarJson(detalhes) ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> ContarTotalCacheAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM empresas_cache;";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    public async Task<RegistroBaseReceitaLocal?> ObterUltimaBaseReceitaAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT id, competencia, pasta_origem, fonte, baixado_em_utc, tamanho_bytes, caminho_arquivo, total_registros
FROM base_rfb_versoes
ORDER BY id DESC
LIMIT 1;";

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new RegistroBaseReceitaLocal(
            Id: reader.GetInt64(0),
            Competencia: reader.GetString(1),
            PastaOrigem: reader.GetString(2),
            Fonte: (FonteBaseReceita)reader.GetInt32(3),
            BaixadoEmUtc: DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
            TamanhoBytes: reader.GetInt64(5),
            CaminhoArquivo: reader.GetString(6),
            TotalRegistros: reader.IsDBNull(7) ? null : reader.GetInt64(7));
    }

    public async Task<long> SalvarBaseReceitaAsync(
        RegistroBaseReceitaLocal registro,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO base_rfb_versoes (
    competencia, pasta_origem, fonte, baixado_em_utc, tamanho_bytes, caminho_arquivo, total_registros
) VALUES (
    $competencia, $pasta_origem, $fonte, $baixado_em_utc, $tamanho_bytes, $caminho_arquivo, $total_registros
);
SELECT last_insert_rowid();";

        cmd.Parameters.AddWithValue("$competencia", registro.Competencia);
        cmd.Parameters.AddWithValue("$pasta_origem", registro.PastaOrigem);
        cmd.Parameters.AddWithValue("$fonte", (int)registro.Fonte);
        cmd.Parameters.AddWithValue("$baixado_em_utc", registro.BaixadoEmUtc.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$tamanho_bytes", registro.TamanhoBytes);
        cmd.Parameters.AddWithValue("$caminho_arquivo", registro.CaminhoArquivo);
        cmd.Parameters.AddWithValue("$total_registros", (object?)registro.TotalRegistros ?? DBNull.Value);

        return Convert.ToInt64(await cmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    public async Task AtualizarTotalRegistrosBaseReceitaAsync(
        long registroId,
        long totalRegistros,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await AbrirConexaoAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE base_rfb_versoes SET total_registros = $total WHERE id = $id;";
        cmd.Parameters.AddWithValue("$total", totalRegistros);
        cmd.Parameters.AddWithValue("$id", registroId);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> AbrirConexaoAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static async Task GarantirColunaExisteAsync(
        SqliteConnection connection,
        string tabela,
        string coluna,
        string definicaoSql,
        CancellationToken cancellationToken)
    {
        await using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = $"PRAGMA table_info({tabela});";

        bool existe = false;
        await using (var reader = await checkCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), coluna, StringComparison.OrdinalIgnoreCase))
                {
                    existe = true;
                    break;
                }
            }
        }

        if (!existe)
        {
            await using var alterCmd = connection.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE {tabela} ADD COLUMN {coluna} {definicaoSql};";
            await alterCmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static RegistroCacheEmpresa LerRegistroCache(SqliteDataReader reader)
    {
        return new RegistroCacheEmpresa(
            CnpjCompleto: reader.GetString(0),
            CnpjBasico: reader.GetString(1),
            RazaoSocial: reader.IsDBNull(2) ? null : reader.GetString(2),
            StatusSimples: (StatusSimplesNacional)reader.GetInt32(3),
            StatusIbsCbs: (StatusRegimeIbsCbs)reader.GetInt32(4),
            Origem: (OrigemResultado)reader.GetInt32(5),
            UltimaVerificacaoUtc: DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture),
            Observacao: reader.IsDBNull(7) ? null : reader.GetString(7),
            Detalhes: reader.IsDBNull(8) ? null : DetalhesConsultaPortal.DesserializarJson(reader.GetString(8)));
    }
}
