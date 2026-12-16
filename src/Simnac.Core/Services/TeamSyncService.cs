using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Simnac.Core.Data;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Serviço de sincronização compartilhada entre usuários via pasta do SharePoint sincronizada pelo OneDrive.
///
/// Arquitetura à prova de conflitos do OneDrive:
/// - O banco SQLite (simnac.db) permanece SEMPRE local em cada PC (%LOCALAPPDATA%\Simnac\).
/// - Novas consultas são gravadas em consultas\ como arquivos JSONL imutáveis com timestamp + usuário + hash.
/// - Na abertura do app e ao concluir lotes, o serviço importa arquivos novos (Last-Write-Wins) e
///   executa consolidação frequente gerando um novo snapshot imutável em consolidado\, limpando os deltas absorvidos.
///
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed partial class TeamSyncService : ITeamSyncService
{
    public const string PastaBaseMensal = "base_mensal";
    public const string PastaConsultas = "consultas";
    public const string PastaConsolidado = "consolidado";
    public const string PastaAtualizacoes = "atualizacoes";

    private const int MinimoArquivosParaConsolidacaoAutomatica = 3;
    private static readonly TimeSpan IdadeMinimaSegurancaPadrao = TimeSpan.FromMinutes(2);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ICacheRepository _cacheRepository;
    private readonly string _diretorioFilaPendente;

    public TeamSyncService(ICacheRepository cacheRepository, string? diretorioFilaPendente = null)
    {
        _cacheRepository = cacheRepository;
        _diretorioFilaPendente = string.IsNullOrWhiteSpace(diretorioFilaPendente)
            ? Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "sync_pendente")
            : diretorioFilaPendente;
    }

    public void InicializarEstruturaCompartilhada(string pastaRaizCompartilhada)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada))
        {
            throw new ArgumentException("Informe o caminho da pasta compartilhada.", nameof(pastaRaizCompartilhada));
        }

        Directory.CreateDirectory(pastaRaizCompartilhada);
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaBaseMensal));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaConsultas));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaConsolidado));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaAtualizacoes));

        string leiaMe = Path.Combine(pastaRaizCompartilhada, "LEIA-ME.txt");
        if (!File.Exists(leiaMe))
        {
            const string conteudo = """
                SIMNAC — PASTA COMPARTILHADA DA EQUIPE (SHAREPOINT / ONEDRIVE)
                ==============================================================

                Esta pasta permite que toda a equipe contábil compartilhe automaticamente:
                - base_mensal\   : Arquivo mensal Simples.zip da Receita Federal (1 pessoa atualiza e todos aproveitam).
                - consultas\     : Lotes recentes consultados por cada pessoa (arquivos únicos por data/hora/usuário).
                - consolidado\   : Base consolidada automaticamente pelo Simnac (evita acúmulo de arquivos).
                - atualizacoes\  : Instalador Simnac-win-Setup.exe e arquivos de atualização automática do app.

                IMPORTANTE:
                - Não renomeie nem edite manualmente os arquivos dentro de 'consultas\' e 'consolidado\'.
                - No OneDrive, mantenha esta pasta sincronizada em cada computador e aponte este caminho no Simnac.
                """;

            File.WriteAllText(leiaMe, conteudo, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
    }

    public async Task<ResultadoPublicacaoEquipe> PublicarConsultasAsync(
        string pastaRaizCompartilhada,
        IEnumerable<RegistroCacheEmpresa> registros,
        string? nomeUsuario = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada))
        {
            return new ResultadoPublicacaoEquipe(false, 0, null, "Pasta compartilhada não configurada.");
        }

        List<RegistroCacheEmpresa> lista = registros.ToList();
        if (lista.Count == 0)
        {
            return new ResultadoPublicacaoEquipe(false, 0, null, "Nenhum registro novo para publicar.");
        }

        if (!Directory.Exists(pastaRaizCompartilhada))
        {
            await EnfileirarPublicacaoPendenteAsync(pastaRaizCompartilhada, lista, nomeUsuario, cancellationToken);
            return new ResultadoPublicacaoEquipe(
                false,
                lista.Count,
                null,
                "Pasta compartilhada indisponível no momento. Consultas salvas na fila local para envio automático na próxima sincronização.");
        }

        try
        {
            return await GravarArquivoConsultasAsync(pastaRaizCompartilhada, lista, nomeUsuario, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await EnfileirarPublicacaoPendenteAsync(pastaRaizCompartilhada, lista, nomeUsuario, cancellationToken);
            return new ResultadoPublicacaoEquipe(
                false,
                lista.Count,
                null,
                $"Não foi possível publicar agora ({ex.Message}). Consultas mantidas na fila local para retentativa.");
        }
    }

    private async Task<ResultadoPublicacaoEquipe> GravarArquivoConsultasAsync(
        string pastaRaizCompartilhada,
        List<RegistroCacheEmpresa> lista,
        string? nomeUsuario,
        CancellationToken cancellationToken)
    {
        await _cacheRepository.InicializarAsync(cancellationToken);
        InicializarEstruturaCompartilhada(pastaRaizCompartilhada);

        string pastaConsultas = Path.Combine(pastaRaizCompartilhada, PastaConsultas);
        string usuarioLimpo = SanitizarUsuario(nomeUsuario ?? Environment.UserName);
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        string hash = Guid.NewGuid().ToString("N")[..6];
        string nomeFinal = $"{timestamp}_{usuarioLimpo}_{hash}.jsonl";

        string caminhoFinal = Path.Combine(pastaConsultas, nomeFinal);
        string caminhoTmp = $"{caminhoFinal}.tmp";

        var sb = new StringBuilder(lista.Count * 256);
        foreach (RegistroCacheEmpresa reg in lista)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.AppendLine(JsonSerializer.Serialize(reg, JsonOptions));
        }

        await File.WriteAllTextAsync(caminhoTmp, sb.ToString(), Encoding.UTF8, cancellationToken);
        File.Move(caminhoTmp, caminhoFinal, overwrite: false);

        long tamanho = new FileInfo(caminhoFinal).Length;
        string chaveArquivo = await CalcularChaveArquivoAsync(caminhoFinal, nomeFinal, cancellationToken);
        await _cacheRepository.RegistrarArquivoSyncImportadoAsync(chaveArquivo, tamanho, cancellationToken);

        return new ResultadoPublicacaoEquipe(
            Publicado: true,
            QuantidadeRegistros: lista.Count,
            CaminhoArquivoGerado: caminhoFinal,
            Mensagem: $"{lista.Count:N0} empresa(s) publicada(s) para a equipe em {nomeFinal}.");
    }

    public async Task<string?> PublicarBaseMensalCompartilhadaAsync(
        string pastaRaizCompartilhada,
        string caminhoArquivoLocal,
        string? competencia = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada)
            || !Directory.Exists(pastaRaizCompartilhada)
            || string.IsNullOrWhiteSpace(caminhoArquivoLocal)
            || !File.Exists(caminhoArquivoLocal))
        {
            return null;
        }

        InicializarEstruturaCompartilhada(pastaRaizCompartilhada);
        string pastaBase = Path.Combine(pastaRaizCompartilhada, PastaBaseMensal);

        string? competenciaLocal = ArquivoBaseMensal.CompetenciaValida(competencia)
            ? competencia
            : ArquivoBaseMensal.TentarExtrairCompetencia(caminhoArquivoLocal, out string extraida)
                ? extraida
                : null;

        // Não publica uma base mais antiga sobre uma competência compartilhada mais recente.
        string? existenteMaisRecente = ArquivoBaseMensal.LocalizarMaisRecenteNoDiretorio(pastaBase);
        if (!string.IsNullOrWhiteSpace(existenteMaisRecente)
            && ArquivoBaseMensal.TentarExtrairCompetencia(existenteMaisRecente, out string competenciaCompartilhada)
            && ArquivoBaseMensal.CompetenciaValida(competenciaLocal)
            && ArquivoBaseMensal.CompararCompetencias(competenciaLocal, competenciaCompartilhada) < 0)
        {
            return existenteMaisRecente;
        }

        string nomeDestino = ArquivoBaseMensal.GerarNomeArquivo(competenciaLocal);
        string caminhoDestino = Path.Combine(pastaBase, nomeDestino);

        if (Path.GetFullPath(caminhoArquivoLocal).Equals(Path.GetFullPath(caminhoDestino), StringComparison.OrdinalIgnoreCase))
        {
            return caminhoDestino;
        }

        string caminhoTmp = $"{caminhoDestino}.tmp";
        await using (var origem = new FileStream(caminhoArquivoLocal, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, useAsync: true))
        await using (var destino = new FileStream(caminhoTmp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true))
        {
            await origem.CopyToAsync(destino, cancellationToken);
        }

        File.Move(caminhoTmp, caminhoDestino, overwrite: true);

        if (ArquivoBaseMensal.EhArquivoMensalPadrao(caminhoDestino))
        {
            ArquivoBaseMensal.RemoverVersoesAnterioresNoDiretorio(pastaBase, caminhoDestino);
        }

        return caminhoDestino;
    }

    public async Task<ResultadoSincronizacaoEquipe> SincronizarEConsolidarAsync(
        string pastaRaizCompartilhada,
        bool forcarConsolidacao = false,
        TimeSpan? idadeMinimaSeguranca = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada) || !Directory.Exists(pastaRaizCompartilhada))
        {
            return new ResultadoSincronizacaoEquipe(
                0, 0, false, 0, null, null,
                "Pasta compartilhada não configurada ou ainda não sincronizada neste computador.");
        }

        await _cacheRepository.InicializarAsync(cancellationToken);
        InicializarEstruturaCompartilhada(pastaRaizCompartilhada);

        // 0) Reenvia publicações pendentes da fila local para esta equipe.
        await ReenviarPublicacoesPendentesAsync(pastaRaizCompartilhada, cancellationToken);

        string pastaConsolidado = Path.Combine(pastaRaizCompartilhada, PastaConsolidado);
        string pastaConsultas = Path.Combine(pastaRaizCompartilhada, PastaConsultas);

        // 1) Importa arquivos novos de consolidado\ e consultas\ para o SQLite local (Last-Write-Wins).
        int arquivosImportados = 0;
        int empresasMescladas = 0;

        IEnumerable<FileInfo> arquivosParaLer = EnumerarJsonlOrdenados(pastaConsolidado)
            .Concat(EnumerarJsonlOrdenados(pastaConsultas));

        foreach (FileInfo arquivo in arquivosParaLer)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string chaveArquivo = await CalcularChaveArquivoAsync(arquivo.FullName, arquivo.Name, cancellationToken);
            if (await _cacheRepository.ArquivoSyncJaImportadoAsync(chaveArquivo, arquivo.Length, cancellationToken)
                || await _cacheRepository.ArquivoSyncJaImportadoAsync(arquivo.Name, arquivo.Length, cancellationToken))
            {
                continue;
            }

            (bool leituraValida, List<RegistroCacheEmpresa> registrosArquivo) = await LerRegistrosJsonlAsync(arquivo.FullName, cancellationToken);
            if (!leituraValida)
            {
                continue;
            }

            if (registrosArquivo.Count > 0)
            {
                empresasMescladas += await _cacheRepository.MesclarCacheMaisRecenteAsync(registrosArquivo, cancellationToken);
            }

            await _cacheRepository.RegistrarArquivoSyncImportadoAsync(chaveArquivo, arquivo.Length, cancellationToken);
            arquivosImportados++;
        }

        // 2) Consolidação frequente segura: gera novo snapshot imutável em consolidado\ e limpa deltas absorvidos.
        TimeSpan margemSeguranca = idadeMinimaSeguranca ?? IdadeMinimaSegurancaPadrao;
        (bool consolidou, int removidos) = await ConsolidarPendentesAsync(
            pastaConsolidado,
            pastaConsultas,
            forcarConsolidacao,
            margemSeguranca,
            cancellationToken);

        // 3) Detecta automaticamente a base mensal mais recente (Simples_MM_AAAA.zip ou Simples.zip) e feed de atualizações.
        string pastaBaseMensal = Path.Combine(pastaRaizCompartilhada, PastaBaseMensal);
        string? caminhoBaseMensal = ArquivoBaseMensal.LocalizarMaisRecenteNoDiretorio(pastaBaseMensal);

        string pastaAtualizacoes = Path.Combine(pastaRaizCompartilhada, PastaAtualizacoes);
        bool possuiFeedUpdate = File.Exists(Path.Combine(pastaAtualizacoes, "releases.win.json"))
                             || File.Exists(Path.Combine(pastaAtualizacoes, "RELEASES"));
        string? caminhoAtualizacoes = possuiFeedUpdate ? pastaAtualizacoes : null;

        string resumo = arquivosImportados > 0
            ? $"Sincronizado: {arquivosImportados} arquivo(s) da equipe importado(s) ({empresasMescladas:N0} registro(s) atualizado(s))."
            : "Base local já está sincronizada com a equipe.";

        if (consolidou)
        {
            resumo += $" Consolidação concluída ({removidos} arquivo(s) agrupado(s)).";
        }

        return new ResultadoSincronizacaoEquipe(
            ArquivosImportados: arquivosImportados,
            EmpresasMescladas: empresasMescladas,
            ConsolidacaoExecutada: consolidou,
            ArquivosConsolidadosRemovidos: removidos,
            CaminhoBaseMensalCompartilhada: caminhoBaseMensal,
            CaminhoAtualizacoesCompartilhado: caminhoAtualizacoes,
            Mensagem: resumo);
    }

    private async Task<(bool Executada, int ArquivosRemovidos)> ConsolidarPendentesAsync(
        string pastaConsolidado,
        string pastaConsultas,
        bool forcar,
        TimeSpan margemSeguranca,
        CancellationToken cancellationToken)
    {
        DateTime limiteUtc = DateTime.UtcNow - margemSeguranca;

        List<FileInfo> deltasElegiveis = EnumerarJsonlOrdenados(pastaConsultas)
            .Where(f => forcar || f.LastWriteTimeUtc <= limiteUtc)
            .ToList();

        List<FileInfo> snapshotsExistentes = EnumerarJsonlOrdenados(pastaConsolidado).ToList();

        // Consolida quando forçado, quando há >= 3 deltas elegíveis ou quando há múltiplos snapshots para unificar.
        bool precisaConsolidar = (forcar && (deltasElegiveis.Count > 0 || snapshotsExistentes.Count > 1))
                              || deltasElegiveis.Count >= MinimoArquivosParaConsolidacaoAutomatica
                              || snapshotsExistentes.Count > 1;

        if (!precisaConsolidar)
        {
            return (false, 0);
        }

        // Mescla todos os snapshots atuais + deltas elegíveis mantendo sempre o registro mais recente por CNPJ.
        var mapaConsolidado = new Dictionary<string, RegistroCacheEmpresa>(StringComparer.Ordinal);
        var arquivosLidosComSucesso = new List<FileInfo>();
        foreach (FileInfo arquivo in snapshotsExistentes.Concat(deltasElegiveis))
        {
            cancellationToken.ThrowIfCancellationRequested();
            (bool leituraValida, List<RegistroCacheEmpresa> registros) = await LerRegistrosJsonlAsync(arquivo.FullName, cancellationToken);
            if (!leituraValida)
            {
                continue;
            }

            arquivosLidosComSucesso.Add(arquivo);
            foreach (RegistroCacheEmpresa reg in registros)
            {
                if (!mapaConsolidado.TryGetValue(reg.CnpjCompleto, out RegistroCacheEmpresa? atual))
                {
                    mapaConsolidado[reg.CnpjCompleto] = reg;
                }
                else if (reg.UltimaVerificacaoUtc >= atual.UltimaVerificacaoUtc)
                {
                    // Preserva detalhes (+ Mais informações) e razão social caso o registro mais recente não os possua.
                    DetalhesConsultaPortal? detalhesFinal = reg.Detalhes ?? atual.Detalhes;
                    string? razaoFinal = !string.IsNullOrWhiteSpace(reg.RazaoSocial) ? reg.RazaoSocial : atual.RazaoSocial;
                    mapaConsolidado[reg.CnpjCompleto] = reg with { Detalhes = detalhesFinal, RazaoSocial = razaoFinal };
                }
                else
                {
                    // Mesmo sendo anterior, recupera detalhes ou razão social ausentes no registro mais recente.
                    DetalhesConsultaPortal? detalhesFinal = atual.Detalhes ?? reg.Detalhes;
                    string? razaoFinal = !string.IsNullOrWhiteSpace(atual.RazaoSocial) ? atual.RazaoSocial : reg.RazaoSocial;
                    if (!ReferenceEquals(detalhesFinal, atual.Detalhes) || !string.Equals(razaoFinal, atual.RazaoSocial, StringComparison.Ordinal))
                    {
                        mapaConsolidado[reg.CnpjCompleto] = atual with { Detalhes = detalhesFinal, RazaoSocial = razaoFinal };
                    }
                }
            }
        }

        if (mapaConsolidado.Count == 0 || arquivosLidosComSucesso.Count == 0)
        {
            return (false, 0);
        }

        // Grava um NOVO arquivo snapshot imutável (nunca sobrescreve arquivo existente no OneDrive).
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        string hash = Guid.NewGuid().ToString("N")[..6];
        string nomeNovoSnapshot = $"consolidado_{timestamp}_{hash}.jsonl";
        string caminhoNovo = Path.Combine(pastaConsolidado, nomeNovoSnapshot);
        string caminhoTmp = $"{caminhoNovo}.tmp";

        var sb = new StringBuilder(mapaConsolidado.Count * 256);
        foreach (RegistroCacheEmpresa reg in mapaConsolidado.Values.OrderBy(r => r.CnpjCompleto, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.AppendLine(JsonSerializer.Serialize(reg, JsonOptions));
        }

        await File.WriteAllTextAsync(caminhoTmp, sb.ToString(), Encoding.UTF8, cancellationToken);
        File.Move(caminhoTmp, caminhoNovo, overwrite: false);

        // Verifica o snapshot gravado antes de remover os arquivos originais.
        (bool snapshotValido, List<RegistroCacheEmpresa> verificacao) = await LerRegistrosJsonlAsync(caminhoNovo, cancellationToken);
        if (!snapshotValido || verificacao.Count != mapaConsolidado.Count)
        {
            return (false, 0);
        }

        long tamanhoNovo = new FileInfo(caminhoNovo).Length;
        string chaveNovo = await CalcularChaveArquivoAsync(caminhoNovo, nomeNovoSnapshot, cancellationToken);
        await _cacheRepository.RegistrarArquivoSyncImportadoAsync(chaveNovo, tamanhoNovo, cancellationToken);

        // Remove os deltas absorvidos e os snapshots antigos substituídos (falhas de lock do OneDrive são ignoradas com segurança).
        int removidos = 0;
        foreach (FileInfo antigo in arquivosLidosComSucesso)
        {
            try
            {
                if (File.Exists(antigo.FullName))
                {
                    File.Delete(antigo.FullName);
                    removidos++;
                }
            }
            catch
            {
                // Se o OneDrive estiver sincronizando o arquivo nesse instante, ele será limpo na próxima consolidação.
            }
        }

        return (true, removidos);
    }

    private static IEnumerable<FileInfo> EnumerarJsonlOrdenados(string diretorio)
    {
        if (!Directory.Exists(diretorio))
        {
            return Enumerable.Empty<FileInfo>();
        }

        return new DirectoryInfo(diretorio)
            .EnumerateFiles("*.jsonl", SearchOption.TopDirectoryOnly)
            .OrderBy(f => f.Name, StringComparer.Ordinal);
    }

    private static async Task<(bool LeituraValida, List<RegistroCacheEmpresa> Registros)> LerRegistrosJsonlAsync(
        string caminhoArquivo,
        CancellationToken cancellationToken)
    {
        var lista = new List<RegistroCacheEmpresa>();
        int linhasNaoVazias = 0;
        int linhasInvalidas = 0;

        try
        {
            await using var fs = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(fs, Encoding.UTF8);

            string? linha;
            while ((linha = await reader.ReadLineAsync(cancellationToken)) is not null)
            {
                if (string.IsNullOrWhiteSpace(linha))
                {
                    continue;
                }

                linhasNaoVazias++;
                try
                {
                    RegistroCacheEmpresa? reg = JsonSerializer.Deserialize<RegistroCacheEmpresa>(linha, JsonOptions);
                    if (reg is not null)
                    {
                        string cnpjNorm = CnpjNormalizer.Normalizar(reg.CnpjCompleto);
                        if (CnpjNormalizer.PossuiFormatoValido(cnpjNorm))
                        {
                            lista.Add(reg with
                            {
                                CnpjCompleto = cnpjNorm,
                                CnpjBasico = CnpjNormalizer.ExtrairCnpjBasico(cnpjNorm)
                            });
                            continue;
                        }
                    }

                    linhasInvalidas++;
                }
                catch
                {
                    linhasInvalidas++;
                }
            }
        }
        catch
        {
            // Arquivo ainda em trânsito/lock pelo OneDrive: não marca como importado para tentar novamente depois.
            return (false, lista);
        }

        // Se o arquivo tinha conteúdo mas nenhuma linha válida foi aproveitada, considera leitura inválida.
        if (linhasNaoVazias > 0 && lista.Count == 0 && linhasInvalidas > 0)
        {
            return (false, lista);
        }

        return (true, lista);
    }

    private static async Task<string> CalcularChaveArquivoAsync(
        string caminhoArquivo,
        string nomeArquivo,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var fs = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] hash = await SHA256.HashDataAsync(fs, cancellationToken);
            return $"{nomeArquivo}|{Convert.ToHexString(hash)[..16]}";
        }
        catch
        {
            return nomeArquivo;
        }
    }

    private async Task EnfileirarPublicacaoPendenteAsync(
        string pastaEquipe,
        List<RegistroCacheEmpresa> registros,
        string? nomeUsuario,
        CancellationToken cancellationToken)
    {
        try
        {
            string pastaFila = ObterDiretorioFilaEquipe(pastaEquipe);
            Directory.CreateDirectory(pastaFila);
            string arquivo = Path.Combine(pastaFila, $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json");
            var payload = new PublicacaoPendentePayload(pastaEquipe, nomeUsuario, registros);
            await File.WriteAllTextAsync(arquivo, JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, cancellationToken);
        }
        catch
        {
            // Ignora falha ao gravar fila local.
        }
    }

    private async Task ReenviarPublicacoesPendentesAsync(string pastaEquipe, CancellationToken cancellationToken)
    {
        string pastaFila = ObterDiretorioFilaEquipe(pastaEquipe);
        if (!Directory.Exists(pastaFila))
        {
            return;
        }

        foreach (string arquivo in Directory.EnumerateFiles(pastaFila, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                string json = await File.ReadAllTextAsync(arquivo, Encoding.UTF8, cancellationToken);
                PublicacaoPendentePayload? payload = JsonSerializer.Deserialize<PublicacaoPendentePayload>(json, JsonOptions);
                if (payload is null || payload.Registros.Count == 0)
                {
                    File.Delete(arquivo);
                    continue;
                }

                ResultadoPublicacaoEquipe res = await GravarArquivoConsultasAsync(
                    pastaEquipe,
                    payload.Registros,
                    payload.NomeUsuario,
                    cancellationToken);

                if (res.Publicado)
                {
                    File.Delete(arquivo);
                }
            }
            catch
            {
                // Mantém na fila para a próxima tentativa.
            }
        }
    }

    private string ObterDiretorioFilaEquipe(string pastaEquipe)
    {
        string normalizada = Path.GetFullPath(pastaEquipe.Trim()).ToLowerInvariant();
        string hashEquipe = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizada)))[..12];
        return Path.Combine(_diretorioFilaPendente, hashEquipe);
    }

    private sealed record PublicacaoPendentePayload(
        string PastaEquipe,
        string? NomeUsuario,
        List<RegistroCacheEmpresa> Registros);

    private static string SanitizarUsuario(string usuario)
    {
        string limpo = RegexCaracteresInvalidos().Replace(usuario.Trim().ToUpperInvariant(), "_");
        if (string.IsNullOrWhiteSpace(limpo))
        {
            return "USUARIO";
        }

        return limpo.Length > 16 ? limpo[..16] : limpo;
    }

    [GeneratedRegex(@"[^A-Z0-9_-]+")]
    private static partial Regex RegexCaracteresInvalidos();
}
