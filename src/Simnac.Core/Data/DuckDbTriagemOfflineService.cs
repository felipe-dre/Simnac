using System.IO.Compression;
using DuckDB.NET.Data;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Data;

/// <summary>
/// Implementação da Camada 1 — Triagem Offline utilizando DuckDB.NET sobre a base pública da Receita Federal.
///
/// Características reais do arquivo Simples.zip da Receita Federal:
/// - Compactado (~300 MB) contendo um único arquivo interno no padrão "F.K03200$W.SIMPLES.CSV.Dxxxxx" (~3,2 GB).
/// - Mais de 50 milhões de linhas, 7 colunas sem cabeçalho, separadas por ';', com aspas duplas e codificação ISO-8859-1.
/// - A 1ª coluna (CNPJ Básico, 8 caracteres) é SEMPRE lida como VARCHAR para preservar zeros à esquerda e CNPJ alfanumérico.
/// </summary>
public sealed class DuckDbTriagemOfflineService : ITriagemOfflineService
{
    private readonly string _diretorioExtracaoCache;
    private readonly SemaphoreSlim _semaforoAcesso = new(1, 1);
    private string? _ultimaAssinaturaContagem;
    private long _ultimaContagemRegistros;

    public DuckDbTriagemOfflineService(string? diretorioExtracaoCache = null)
    {
        _diretorioExtracaoCache = string.IsNullOrWhiteSpace(diretorioExtracaoCache)
            ? Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "base_rfb")
            : diretorioExtracaoCache;
    }

    public Task<bool> ValidarBaseAsync(string caminhoArquivoBase, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(caminhoArquivoBase) || !File.Exists(caminhoArquivoBase))
        {
            return Task.FromResult(false);
        }

        string ext = Path.GetExtension(caminhoArquivoBase).ToLowerInvariant();
        if (ext == ".parquet" || ext == ".csv")
        {
            return Task.FromResult(true);
        }

        if (ext == ".zip")
        {
            try
            {
                using ZipArchive archive = ZipFile.OpenRead(caminhoArquivoBase);
                return Task.FromResult(archive.Entries.Any(e => e.Length > 0));
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        // Aceita também o dump já extraído da Receita Federal (ex.: F.K03200$W.SIMPLES.CSV.D61114)
        string nomeArquivo = Path.GetFileName(caminhoArquivoBase);
        bool pareceDumpRfb = nomeArquivo.Contains("SIMPLES", StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(pareceDumpRfb);
    }

    public async Task<IReadOnlyDictionary<string, RegistroSimplesOffline>> ConsultarLoteOfflineAsync(
        string caminhoArquivoBase,
        IEnumerable<string> cnpjsBasicos,
        IProgress<string>? progresso = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(caminhoArquivoBase) || !File.Exists(caminhoArquivoBase))
        {
            throw new FileNotFoundException("Arquivo da base pública do Simples não encontrado.", caminhoArquivoBase);
        }

        List<string> chavesUnicas = cnpjsBasicos
            .Select(CnpjNormalizer.ExtrairCnpjBasico)
            .Where(c => c.Length == CnpjNormalizer.TamanhoCnpjBasico)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var resultado = new Dictionary<string, RegistroSimplesOffline>(StringComparer.Ordinal);
        if (chavesUnicas.Count == 0)
        {
            return resultado;
        }

        await _semaforoAcesso.WaitAsync(cancellationToken);
        try
        {
            string caminhoParaDuckDb = await PrepararArquivoParaLeituraAsync(caminhoArquivoBase, progresso, cancellationToken);
            bool isParquet = Path.GetExtension(caminhoParaDuckDb).Equals(".parquet", StringComparison.OrdinalIgnoreCase);

            progresso?.Report($"Executando cruzamento DuckDB para {chavesUnicas.Count:N0} CNPJs básicos...");

            await using var connection = new DuckDBConnection("DataSource=:memory:");
            await connection.OpenAsync(cancellationToken);

            await CriarEPopularTabelaTemporariaAsync(connection, chavesUnicas, cancellationToken);

            string sql = isParquet
                ? MontarSqlParquet(caminhoParaDuckDb)
                : MontarSqlCsvReceita(caminhoParaDuckDb);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                string cnpjBasico = reader.GetString(0);
                string opcaoSimples = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                string? dataOpcaoSimples = NormalizarDataRfb(reader.IsDBNull(2) ? null : reader.GetString(2));
                string? dataExclusaoSimples = NormalizarDataRfb(reader.IsDBNull(3) ? null : reader.GetString(3));
                string opcaoMei = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
                string? dataOpcaoMei = NormalizarDataRfb(reader.IsDBNull(5) ? null : reader.GetString(5));
                string? dataExclusaoMei = NormalizarDataRfb(reader.IsDBNull(6) ? null : reader.GetString(6));

                resultado[cnpjBasico] = new RegistroSimplesOffline(
                    CnpjBasico: cnpjBasico,
                    OptanteSimples: opcaoSimples.Equals("S", StringComparison.OrdinalIgnoreCase),
                    DataOpcaoSimples: dataOpcaoSimples,
                    DataExclusaoSimples: dataExclusaoSimples,
                    OptanteMei: opcaoMei.Equals("S", StringComparison.OrdinalIgnoreCase),
                    DataOpcaoMei: dataOpcaoMei,
                    DataExclusaoMei: dataExclusaoMei);
            }

            progresso?.Report($"Triagem offline concluída: {resultado.Count:N0} CNPJs localizados na base pública.");
            return resultado;
        }
        finally
        {
            _semaforoAcesso.Release();
        }
    }

    /// <summary>
    /// Conta o total de empresas da base pública (Parquet via metadados DuckDB ou CSV/ZIP via varredura rápida em streaming).
    /// </summary>
    public async Task<long> ContarRegistrosBaseAsync(
        string caminhoArquivoBase,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(caminhoArquivoBase) || !File.Exists(caminhoArquivoBase))
        {
            return 0;
        }

        await _semaforoAcesso.WaitAsync(cancellationToken);
        try
        {
            var infoArquivo = new FileInfo(caminhoArquivoBase);
            string assinaturaAtual = $"{infoArquivo.FullName}|{infoArquivo.Length}|{infoArquivo.LastWriteTimeUtc.Ticks}";
            if (string.Equals(_ultimaAssinaturaContagem, assinaturaAtual, StringComparison.Ordinal))
            {
                return _ultimaContagemRegistros;
            }

            string caminhoPreparado = await PrepararArquivoParaLeituraAsync(caminhoArquivoBase, null, cancellationToken);
            long total;
            if (Path.GetExtension(caminhoPreparado).Equals(".parquet", StringComparison.OrdinalIgnoreCase))
            {
                await using var connection = new DuckDBConnection("DataSource=:memory:");
                await connection.OpenAsync(cancellationToken);
                await using var cmd = connection.CreateCommand();
                string escaped = caminhoPreparado.Replace("\\", "/").Replace("'", "''");
                cmd.CommandText = $"SELECT COUNT(*) FROM read_parquet('{escaped}');";
                object? scalar = await cmd.ExecuteScalarAsync(cancellationToken);
                total = scalar is null ? 0 : Convert.ToInt64(scalar);
            }
            else
            {
                // Varredura rápida de quebras de linha em blocos de 1 MB (baixo consumo de RAM para arquivos de >3 GB).
                const int bufferSize = 1024 * 1024;
                byte[] buffer = new byte[bufferSize];
                long linhas = 0;
                byte ultimoByte = 0;
                bool possuiConteudo = false;

                await using var stream = new FileStream(
                    caminhoPreparado,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize,
                    FileOptions.SequentialScan | FileOptions.Asynchronous);

                int lidos;
                while ((lidos = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    possuiConteudo = true;
                    for (int i = 0; i < lidos; i++)
                    {
                        if (buffer[i] == (byte)'\n')
                        {
                            linhas++;
                        }
                    }

                    ultimoByte = buffer[lidos - 1];
                }

                // Se a última linha não terminar com '\n', contabiliza-a também.
                if (possuiConteudo && ultimoByte != (byte)'\n')
                {
                    linhas++;
                }

                total = linhas;
            }

            _ultimaAssinaturaContagem = assinaturaAtual;
            _ultimaContagemRegistros = total;
            return total;
        }
        finally
        {
            _semaforoAcesso.Release();
        }
    }

    /// <summary>
    /// Se a fonte for um arquivo .zip (como Simples.zip), extrai o arquivo interno em diretório de cache local,
    /// reaproveitando a extração anterior caso o .zip não tenha mudado (evita reextrair ~3,2 GB a cada lote).
    /// </summary>
    private async Task<string> PrepararArquivoParaLeituraAsync(
        string caminhoArquivoBase,
        IProgress<string>? progresso,
        CancellationToken cancellationToken)
    {
        if (!Path.GetExtension(caminhoArquivoBase).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return caminhoArquivoBase;
        }

        Directory.CreateDirectory(_diretorioExtracaoCache);

        var zipInfo = new FileInfo(caminhoArquivoBase);
        string assinaturaZip = $"{zipInfo.Name}|{zipInfo.Length}|{zipInfo.LastWriteTimeUtc.Ticks}";
        string caminhoMeta = Path.Combine(_diretorioExtracaoCache, "simples_cache.meta");

        using ZipArchive archive = ZipFile.OpenRead(caminhoArquivoBase);
        ZipArchiveEntry? entradaPrincipal = archive.Entries
            .Where(e => e.Length > 0)
            .OrderByDescending(e => e.Length)
            .FirstOrDefault();

        if (entradaPrincipal is null)
        {
            throw new InvalidDataException("O arquivo Simples.zip não contém nenhum arquivo de dados válido.");
        }

        string nomeSeguro = Path.GetFileName(entradaPrincipal.Name);
        string caminhoExtraido = Path.Combine(_diretorioExtracaoCache, nomeSeguro);

        if (File.Exists(caminhoExtraido) && File.Exists(caminhoMeta))
        {
            string metaSalva = await File.ReadAllTextAsync(caminhoMeta, cancellationToken);
            if (metaSalva.Trim() == assinaturaZip)
            {
                progresso?.Report("Reaproveitando base Simples já extraída em cache local...");
                return caminhoExtraido;
            }
        }

        progresso?.Report($"Extraindo base {nomeSeguro} ({entradaPrincipal.Length / (1024d * 1024d):N0} MB) para leitura DuckDB...");

        await using (Stream origem = entradaPrincipal.Open())
        await using (var destino = new FileStream(caminhoExtraido, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1024 * 1024, useAsync: true))
        {
            await origem.CopyToAsync(destino, cancellationToken);
        }

        await File.WriteAllTextAsync(caminhoMeta, assinaturaZip, cancellationToken);
        return caminhoExtraido;
    }

    private static async Task CriarEPopularTabelaTemporariaAsync(
        DuckDBConnection connection,
        IReadOnlyList<string> chavesUnicas,
        CancellationToken cancellationToken)
    {
        await using (var createCmd = connection.CreateCommand())
        {
            createCmd.CommandText = "CREATE TEMP TABLE lote_cnpjs (cnpj_basico VARCHAR);";
            await createCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var transaction = connection.BeginTransaction();
        await using var insertCmd = connection.CreateCommand();
        insertCmd.Transaction = transaction;
        insertCmd.CommandText = "INSERT INTO lote_cnpjs VALUES ($1);";

        var param = new DuckDBParameter();
        insertCmd.Parameters.Add(param);

        foreach (string cnpjBasico in chavesUnicas)
        {
            cancellationToken.ThrowIfCancellationRequested();
            param.Value = cnpjBasico;
            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        transaction.Commit();
    }

    private static string MontarSqlCsvReceita(string caminhoCsv)
    {
        string escaped = caminhoCsv.Replace("\\", "/").Replace("'", "''");

        // Todas as 7 colunas são lidas como VARCHAR em ISO-8859-1 (latin-1) sem cabeçalho.
        return $@"
SELECT
    CASE
        WHEN LENGTH(TRIM(s.cnpj_basico)) < 8 THEN LPAD(TRIM(s.cnpj_basico), 8, '0')
        ELSE UPPER(TRIM(s.cnpj_basico))
    END AS cnpj_basico,
    UPPER(TRIM(COALESCE(s.opcao_simples, ''))) AS opcao_simples,
    TRIM(COALESCE(s.data_opcao_simples, '')) AS data_opcao_simples,
    TRIM(COALESCE(s.data_exclusao_simples, '')) AS data_exclusao_simples,
    UPPER(TRIM(COALESCE(s.opcao_mei, ''))) AS opcao_mei,
    TRIM(COALESCE(s.data_opcao_mei, '')) AS data_opcao_mei,
    TRIM(COALESCE(s.data_exclusao_mei, '')) AS data_exclusao_mei
FROM read_csv('{escaped}',
    delim=';',
    quote='""',
    header=false,
    encoding='latin-1',
    ignore_errors=true,
    columns={{
        'cnpj_basico': 'VARCHAR',
        'opcao_simples': 'VARCHAR',
        'data_opcao_simples': 'VARCHAR',
        'data_exclusao_simples': 'VARCHAR',
        'opcao_mei': 'VARCHAR',
        'data_opcao_mei': 'VARCHAR',
        'data_exclusao_mei': 'VARCHAR'
    }}) AS s
INNER JOIN lote_cnpjs l
    ON (CASE
            WHEN LENGTH(TRIM(s.cnpj_basico)) < 8 THEN LPAD(TRIM(s.cnpj_basico), 8, '0')
            ELSE UPPER(TRIM(s.cnpj_basico))
        END) = l.cnpj_basico;";
    }

    private static string MontarSqlParquet(string caminhoParquet)
    {
        string escaped = caminhoParquet.Replace("\\", "/").Replace("'", "''");

        // Espelhos Parquet (ex.: CNPJ Aberto / Casa dos Dados) seguem os mesmos nomes canônicos da Receita.
        return $@"
SELECT
    CASE
        WHEN LENGTH(TRIM(CAST(s.cnpj_basico AS VARCHAR))) < 8 THEN LPAD(TRIM(CAST(s.cnpj_basico AS VARCHAR)), 8, '0')
        ELSE UPPER(TRIM(CAST(s.cnpj_basico AS VARCHAR)))
    END AS cnpj_basico,
    UPPER(TRIM(COALESCE(CAST(s.opcao_simples AS VARCHAR), ''))) AS opcao_simples,
    TRIM(COALESCE(CAST(s.data_opcao_simples AS VARCHAR), '')) AS data_opcao_simples,
    TRIM(COALESCE(CAST(s.data_exclusao_simples AS VARCHAR), '')) AS data_exclusao_simples,
    UPPER(TRIM(COALESCE(CAST(s.opcao_mei AS VARCHAR), ''))) AS opcao_mei,
    TRIM(COALESCE(CAST(s.data_opcao_mei AS VARCHAR), '')) AS data_opcao_mei,
    TRIM(COALESCE(CAST(s.data_exclusao_mei AS VARCHAR), '')) AS data_exclusao_mei
FROM read_parquet('{escaped}') AS s
INNER JOIN lote_cnpjs l
    ON (CASE
            WHEN LENGTH(TRIM(CAST(s.cnpj_basico AS VARCHAR))) < 8 THEN LPAD(TRIM(CAST(s.cnpj_basico AS VARCHAR)), 8, '0')
            ELSE UPPER(TRIM(CAST(s.cnpj_basico AS VARCHAR)))
        END) = l.cnpj_basico;";
    }

    private static string? NormalizarDataRfb(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor) || valor == "00000000")
        {
            return null;
        }

        return valor.Trim();
    }
}
