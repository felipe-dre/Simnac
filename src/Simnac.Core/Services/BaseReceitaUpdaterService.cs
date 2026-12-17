using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Simnac.Core.Data;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Serviço responsável pela descoberta dinâmica da competência mais recente da base pública Simples.zip,
/// download resiliente via streaming com fallback automático (Receita Federal → Mirror Casa dos Dados)
/// e controle de versão persistido no SQLite local.
/// Thread-safety: instâncias podem ser reutilizadas entre chamadas assíncronas desde que operações
/// concorrentes de download para o mesmo destino sejam serializadas pelo chamador.
///
/// Autor: Felipe S — 2026-12-17
/// </summary>
public sealed partial class BaseReceitaUpdaterService : IBaseReceitaUpdaterService
{
    public const string NomeHttpClient = "SimnacBaseReceita";
    public const string UrlIndiceReceitaFederal = "https://arquivos.receitafederal.gov.br/dados/cnpj/dados_abertos_cnpj/";
    public const string UrlIndiceCasaDosDados = "https://dados-abertos-rf-cnpj.casadosdados.com.br/arquivos/";
    public const string UserAgentPadrao = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Simnac/1.1";

    // Buffer de 80 KB para evitar pressão na RAM durante streaming de ~310 MB.
    private const int TamanhoBufferStreamingBytes = 81_920;

    private readonly ICacheRepository _cacheRepository;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly HttpClient? _httpClientDireto;
    private readonly string _caminhoDestinoZip;
    private readonly int _maxTentativasPorFonte;
    private readonly TimeSpan _timeoutDescoberta;
    private readonly TimeSpan _intervaloRetentativa;

    /// <summary>
    /// Construtor recomendado (Diretriz [30] Dow DevSecOps): recebe IHttpClientFactory para
    /// gerenciamento resiliente de conexões, rotação de DNS e prevenção de exaustão de sockets.
    /// </summary>
    public BaseReceitaUpdaterService(
        ICacheRepository cacheRepository,
        IHttpClientFactory httpClientFactory,
        string? caminhoDestinoZip = null,
        int maxTentativasPorFonte = 2,
        TimeSpan? timeoutDescoberta = null,
        TimeSpan? intervaloRetentativa = null)
    {
        ArgumentNullException.ThrowIfNull(cacheRepository);
        ArgumentNullException.ThrowIfNull(httpClientFactory);

        _cacheRepository = cacheRepository;
        _httpClientFactory = httpClientFactory;
        _caminhoDestinoZip = string.IsNullOrWhiteSpace(caminhoDestinoZip)
            ? SimnacStoragePaths.ObterCaminhoSimplesZipPadrao()
            : caminhoDestinoZip;
        _maxTentativasPorFonte = Math.Max(1, maxTentativasPorFonte);
        _timeoutDescoberta = timeoutDescoberta ?? TimeSpan.FromSeconds(20);
        _intervaloRetentativa = intervaloRetentativa ?? TimeSpan.FromMilliseconds(800);
    }

    /// <summary>
    /// Construtor auxiliar para testes unitários com HttpMessageHandler mockado.
    /// </summary>
    public BaseReceitaUpdaterService(
        ICacheRepository cacheRepository,
        HttpClient? httpClient = null,
        string? caminhoDestinoZip = null,
        int maxTentativasPorFonte = 2,
        TimeSpan? timeoutDescoberta = null,
        TimeSpan? intervaloRetentativa = null)
    {
        ArgumentNullException.ThrowIfNull(cacheRepository);

        _cacheRepository = cacheRepository;
        _httpClientDireto = httpClient ?? CriarHttpClientPadrao();
        _caminhoDestinoZip = string.IsNullOrWhiteSpace(caminhoDestinoZip)
            ? SimnacStoragePaths.ObterCaminhoSimplesZipPadrao()
            : caminhoDestinoZip;
        _maxTentativasPorFonte = Math.Max(1, maxTentativasPorFonte);
        _timeoutDescoberta = timeoutDescoberta ?? TimeSpan.FromSeconds(20);
        _intervaloRetentativa = intervaloRetentativa ?? TimeSpan.FromMilliseconds(800);
    }

    private HttpClient ObterHttpClient()
    {
        if (_httpClientFactory is not null)
        {
            return _httpClientFactory.CreateClient(NomeHttpClient);
        }

        return _httpClientDireto ?? CriarHttpClientPadrao();
    }

    public async Task<RegistroBaseReceitaLocal?> ObterBaseLocalAsync(CancellationToken cancellationToken = default)
    {
        await _cacheRepository.InicializarAsync(cancellationToken);
        return await _cacheRepository.ObterUltimaBaseReceitaAsync(cancellationToken);
    }

    public async Task<BaseReceitaDisponivel> DescobrirUltimaVersaoDisponivelAsync(CancellationToken cancellationToken = default)
    {
        Exception? erroPrimaria = null;

        // 1) Tenta primeiro o índice oficial da Receita Federal (com retentativas leves).
        try
        {
            return await DescobrirComRetentativasAsync(
                FonteBaseReceita.ReceitaFederal,
                UrlIndiceReceitaFederal,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            erroPrimaria = ex;
        }

        // 2) Em caso de falha/timeout/HTTP 403/5xx na Receita, aciona automaticamente o Mirror Casa dos Dados.
        try
        {
            return await DescobrirComRetentativasAsync(
                FonteBaseReceita.MirrorCasaDosDados,
                UrlIndiceCasaDosDados,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception erroMirror)
        {
            throw new HttpRequestException(
                $"Não foi possível consultar a base pública na Receita Federal ({erroPrimaria?.Message}) nem no Mirror Casa dos Dados ({erroMirror.Message}).",
                erroMirror);
        }
    }

    public async Task<ResultadoVerificacaoBase> VerificarStatusAsync(CancellationToken cancellationToken = default)
    {
        RegistroBaseReceitaLocal? local = await ObterBaseLocalAsync(cancellationToken);
        bool arquivoIntegro = local is not null && ArquivoZipEstaIntegro(local.CaminhoArquivo, local.TamanhoBytes);

        BaseReceitaDisponivel remota = await DescobrirUltimaVersaoDisponivelAsync(cancellationToken);
        bool atualizada = local is not null
            && arquivoIntegro
            && string.CompareOrdinal(local.Competencia, remota.Competencia) >= 0;

        string mensagem = atualizada
            ? $"Base atualizada (competência {local!.Competencia})."
            : local is null
                ? $"Nenhuma base baixada localmente. Competência {remota.Competencia} disponível em {FormatarNomeFonte(remota.Fonte)}."
                : !arquivoIntegro
                    ? $"Arquivo local ausente ou corrompido. Competência {remota.Competencia} disponível para download."
                    : $"Nova versão disponível: {remota.Competencia} (local: {local.Competencia}).";

        return new ResultadoVerificacaoBase(local, remota, atualizada, arquivoIntegro, mensagem);
    }

    public async Task<ResultadoAtualizacaoBase> VerificarEBaixarAsync(
        bool forcarAtualizacao = false,
        IProgress<BaseDownloadProgress>? progresso = null,
        CancellationToken cancellationToken = default)
    {
        RegistroBaseReceitaLocal? local = await ObterBaseLocalAsync(cancellationToken);

        progresso?.Report(new BaseDownloadProgress(
            FonteBaseReceita.ReceitaFederal,
            local?.Competencia ?? "—",
            0,
            null,
            0,
            0,
            "Verificando competência mais recente na Receita Federal..."));

        BaseReceitaDisponivel remota = await DescobrirUltimaVersaoDisponivelAsync(cancellationToken);
        string caminhoDestinoCompetencia = ResolverCaminhoDestinoParaCompetencia(remota.Competencia);

        // Evita re-download desnecessário (~310 MB) se a competência mais recente já estiver local e íntegra.
        if (!forcarAtualizacao
            && local is not null
            && ArquivoBaseMensal.CompararCompetencias(local.Competencia, remota.Competencia) >= 0
            && ArquivoZipEstaIntegro(local.CaminhoArquivo, local.TamanhoBytes))
        {
            string msgAtualizada = $"Base já está na competência mais recente ({ArquivoBaseMensal.FormatarCompetenciaExibicao(local.Competencia)}). Download ignorado.";
            progresso?.Report(new BaseDownloadProgress(
                local.Fonte,
                local.Competencia,
                local.TamanhoBytes,
                local.TamanhoBytes,
                100,
                0,
                msgAtualizada));

            return new ResultadoAtualizacaoBase(
                DownloadRealizado: false,
                JaEstavaAtualizada: true,
                RegistroLocal: local,
                Mensagem: msgAtualizada);
        }

        // Também evita re-download se o arquivo da mesma competência já existir íntegro no diretório de destino.
        if (!forcarAtualizacao && ArquivoZipEstaIntegro(caminhoDestinoCompetencia, tamanhoEsperado: null))
        {
            long tamanhoExistente = new FileInfo(caminhoDestinoCompetencia).Length;
            var registroExistente = new RegistroBaseReceitaLocal(
                Id: local?.Id ?? 0,
                Competencia: remota.Competencia,
                PastaOrigem: remota.PastaOrigem,
                Fonte: remota.Fonte,
                BaixadoEmUtc: local?.BaixadoEmUtc ?? new DateTimeOffset(File.GetLastWriteTimeUtc(caminhoDestinoCompetencia), TimeSpan.Zero),
                TamanhoBytes: tamanhoExistente,
                CaminhoArquivo: caminhoDestinoCompetencia,
                TotalRegistros: local?.CaminhoArquivo == caminhoDestinoCompetencia ? local.TotalRegistros : null);

            if (local is null || !string.Equals(local.CaminhoArquivo, caminhoDestinoCompetencia, StringComparison.OrdinalIgnoreCase))
            {
                long idExistente = await _cacheRepository.SalvarBaseReceitaAsync(registroExistente, cancellationToken);
                registroExistente = registroExistente with { Id = idExistente };
            }

            string msgExistente = $"Base já está na competência mais recente ({ArquivoBaseMensal.FormatarCompetenciaExibicao(remota.Competencia)}). Download ignorado.";
            progresso?.Report(new BaseDownloadProgress(
                registroExistente.Fonte,
                registroExistente.Competencia,
                tamanhoExistente,
                tamanhoExistente,
                100,
                0,
                msgExistente));

            return new ResultadoAtualizacaoBase(
                DownloadRealizado: false,
                JaEstavaAtualizada: true,
                RegistroLocal: registroExistente,
                Mensagem: msgExistente);
        }

        // Executa o download da fonte descoberta; se a Receita falhar durante a transferência, tenta fallback no Mirror.
        BaseReceitaDisponivel fonteUsada = remota;
        string caminhoFinal = caminhoDestinoCompetencia;
        long tamanhoFinal;
        try
        {
            tamanhoFinal = await BaixarComStreamingAsync(fonteUsada, caminhoFinal, progresso, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (fonteUsada.Fonte == FonteBaseReceita.ReceitaFederal)
        {
            progresso?.Report(new BaseDownloadProgress(
                FonteBaseReceita.MirrorCasaDosDados,
                fonteUsada.Competencia,
                0,
                null,
                0,
                0,
                $"Receita Federal indisponível ({ex.Message}). Acionando Mirror Casa dos Dados..."));

            fonteUsada = await DescobrirComRetentativasAsync(
                FonteBaseReceita.MirrorCasaDosDados,
                UrlIndiceCasaDosDados,
                cancellationToken);

            caminhoFinal = ResolverCaminhoDestinoParaCompetencia(fonteUsada.Competencia);
            tamanhoFinal = await BaixarComStreamingAsync(fonteUsada, caminhoFinal, progresso, cancellationToken);
        }

        string? diretorioFinal = Path.GetDirectoryName(caminhoFinal);
        if (!string.IsNullOrWhiteSpace(diretorioFinal) && ArquivoBaseMensal.EhArquivoMensalPadrao(caminhoFinal))
        {
            ArquivoBaseMensal.RemoverVersoesAnterioresNoDiretorio(diretorioFinal, caminhoFinal);
        }

        var novoRegistro = new RegistroBaseReceitaLocal(
            Id: 0,
            Competencia: fonteUsada.Competencia,
            PastaOrigem: fonteUsada.PastaOrigem,
            Fonte: fonteUsada.Fonte,
            BaixadoEmUtc: DateTimeOffset.UtcNow,
            TamanhoBytes: tamanhoFinal,
            CaminhoArquivo: caminhoFinal);

        long idSalvo = await _cacheRepository.SalvarBaseReceitaAsync(novoRegistro, cancellationToken);
        RegistroBaseReceitaLocal registroPersistido = novoRegistro with { Id = idSalvo };

        string msgConclusao = $"Base {registroPersistido.Competencia} atualizada com sucesso via {FormatarNomeFonte(registroPersistido.Fonte)}.";
        progresso?.Report(new BaseDownloadProgress(
            registroPersistido.Fonte,
            registroPersistido.Competencia,
            tamanhoFinal,
            tamanhoFinal,
            100,
            0,
            msgConclusao));

        return new ResultadoAtualizacaoBase(
            DownloadRealizado: true,
            JaEstavaAtualizada: false,
            RegistroLocal: registroPersistido,
            Mensagem: msgConclusao);
    }

    /// <summary>
    /// Analisa o HTML de listagem da Receita Federal e retorna a pasta AAAA-MM mais recente.
    /// </summary>
    public static string? ExtrairPastaMaisRecenteReceita(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        string? maisRecente = null;
        foreach (Match match in RegexPastaReceita().Matches(html))
        {
            string candidato = match.Groups[1].Value;
            if (!CompetenciaAnoMesValida(candidato))
            {
                continue;
            }

            if (maisRecente is null || string.CompareOrdinal(candidato, maisRecente) > 0)
            {
                maisRecente = candidato;
            }
        }

        return maisRecente;
    }

    /// <summary>
    /// Analisa o HTML de listagem do Mirror Casa dos Dados e retorna a pasta AAAA-MM-DD mais recente.
    /// </summary>
    public static string? ExtrairPastaMaisRecenteCasaDosDados(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        string? maisRecente = null;
        foreach (Match match in RegexPastaCasaDosDados().Matches(html))
        {
            string candidato = match.Groups[1].Value;
            if (!DateOnly.TryParseExact(candidato, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                continue;
            }

            if (maisRecente is null || string.CompareOrdinal(candidato, maisRecente) > 0)
            {
                maisRecente = candidato;
            }
        }

        return maisRecente;
    }

    public static string FormatarNomeFonte(FonteBaseReceita fonte) => fonte switch
    {
        FonteBaseReceita.ReceitaFederal => "Receita Federal",
        FonteBaseReceita.MirrorCasaDosDados => "Mirror Casa dos Dados",
        _ => fonte.ToString()
    };

    private async Task<BaseReceitaDisponivel> DescobrirComRetentativasAsync(
        FonteBaseReceita fonte,
        string urlIndice,
        CancellationToken cancellationToken)
    {
        Exception? ultimoErro = null;

        for (int tentativa = 1; tentativa <= _maxTentativasPorFonte; tentativa++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(_timeoutDescoberta);

                using var request = CriarRequisicaoGet(urlIndice);
                using HttpResponseMessage response = await ObterHttpClient().SendAsync(
                    request,
                    HttpCompletionOption.ResponseContentRead,
                    timeoutCts.Token);

                response.EnsureSuccessStatusCode();
                string html = await response.Content.ReadAsStringAsync(timeoutCts.Token);

                if (fonte == FonteBaseReceita.ReceitaFederal)
                {
                    string? pasta = ExtrairPastaMaisRecenteReceita(html);
                    if (string.IsNullOrWhiteSpace(pasta))
                    {
                        throw new InvalidDataException("Nenhuma pasta de competência AAAA-MM/ encontrada no índice da Receita Federal.");
                    }

                    return new BaseReceitaDisponivel(
                        Competencia: pasta,
                        PastaOrigem: pasta,
                        UrlDownload: $"{urlIndice.TrimEnd('/')}/{pasta}/Simples.zip",
                        Fonte: fonte);
                }
                else
                {
                    string? pasta = ExtrairPastaMaisRecenteCasaDosDados(html);
                    if (string.IsNullOrWhiteSpace(pasta))
                    {
                        throw new InvalidDataException("Nenhuma pasta AAAA-MM-DD/ encontrada no índice do Mirror Casa dos Dados.");
                    }

                    // Normaliza AAAA-MM-DD para competência canônica AAAA-MM para comparação uniforme no SQLite.
                    string competencia = pasta[..7];
                    return new BaseReceitaDisponivel(
                        Competencia: competencia,
                        PastaOrigem: pasta,
                        UrlDownload: $"{urlIndice.TrimEnd('/')}/{pasta}/Simples.zip",
                        Fonte: fonte);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                ultimoErro = ex;
                if (tentativa < _maxTentativasPorFonte)
                {
                    await Task.Delay(_intervaloRetentativa, cancellationToken);
                }
            }
        }

        throw ultimoErro ?? new HttpRequestException($"Falha ao consultar {FormatarNomeFonte(fonte)}.");
    }

    private string ResolverCaminhoDestinoParaCompetencia(string? competencia)
    {
        if (ArquivoBaseMensal.EhBaseMensalReconhecida(_caminhoDestinoZip)
            && ArquivoBaseMensal.CompetenciaValida(competencia))
        {
            string? diretorio = Path.GetDirectoryName(_caminhoDestinoZip);
            string nomePadronizado = ArquivoBaseMensal.GerarNomeArquivo(competencia);
            return string.IsNullOrWhiteSpace(diretorio)
                ? nomePadronizado
                : Path.Combine(diretorio, nomePadronizado);
        }

        return _caminhoDestinoZip;
    }

    /// <summary>
    /// Faz download em streaming (buffer de 80 KB) para um arquivo temporário .part,
    /// valida a integridade estrutural do ZIP e só então realiza a troca atômica para o arquivo final.
    /// </summary>
    private async Task<long> BaixarComStreamingAsync(
        BaseReceitaDisponivel destinoRemoto,
        string caminhoDestinoFinal,
        IProgress<BaseDownloadProgress>? progresso,
        CancellationToken cancellationToken)
    {
        string? diretorioDestino = Path.GetDirectoryName(caminhoDestinoFinal);
        if (!string.IsNullOrWhiteSpace(diretorioDestino))
        {
            Directory.CreateDirectory(diretorioDestino);
        }

        string caminhoPart = $"{caminhoDestinoFinal}.part";
        RemoverArquivoSeExistir(caminhoPart);

        try
        {
            using var request = CriarRequisicaoGet(destinoRemoto.UrlDownload);
            using HttpResponseMessage response = await ObterHttpClient().SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            long bytesBaixados = 0;
            byte[] buffer = new byte[TamanhoBufferStreamingBytes];
            var cronometro = Stopwatch.StartNew();
            long ultimoReporteMs = 0;

            progresso?.Report(new BaseDownloadProgress(
                destinoRemoto.Fonte,
                destinoRemoto.Competencia,
                0,
                totalBytes,
                0,
                0,
                $"Baixando competência {destinoRemoto.Competencia} via {FormatarNomeFonte(destinoRemoto.Fonte)}..."));

            await using (Stream redeStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var arquivoStream = new FileStream(
                caminhoPart,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                TamanhoBufferStreamingBytes,
                useAsync: true))
            {
                int lidos;
                while ((lidos = await redeStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    await arquivoStream.WriteAsync(buffer.AsMemory(0, lidos), cancellationToken);
                    bytesBaixados += lidos;

                    long decorridoMs = cronometro.ElapsedMilliseconds;
                    if (decorridoMs - ultimoReporteMs >= 150)
                    {
                        ultimoReporteMs = decorridoMs;
                        double velocidade = decorridoMs > 0 ? bytesBaixados / (decorridoMs / 1000.0) : 0;
                        double percentual = totalBytes is > 0
                            ? Math.Min(99.9, bytesBaixados * 100.0 / totalBytes.Value)
                            : 0;

                        progresso?.Report(new BaseDownloadProgress(
                            destinoRemoto.Fonte,
                            destinoRemoto.Competencia,
                            bytesBaixados,
                            totalBytes,
                            percentual,
                            velocidade,
                            $"Baixando competência {destinoRemoto.Competencia} via {FormatarNomeFonte(destinoRemoto.Fonte)}..."));
                    }
                }

                await arquivoStream.FlushAsync(cancellationToken);
            }

            // Verifica se o tamanho final confere com o Content-Length anunciado pelo servidor.
            if (totalBytes is > 0 && bytesBaixados != totalBytes.Value)
            {
                throw new IOException($"Download incompleto: recebidos {bytesBaixados:N0} de {totalBytes.Value:N0} bytes.");
            }

            // Garante que o arquivo baixado é realmente um ZIP válido (evita gravar HTML de erro HTTP 200).
            if (!ArquivoZipEstaIntegro(caminhoPart, tamanhoEsperado: null))
            {
                throw new InvalidDataException("O arquivo baixado não é um arquivo ZIP válido da Receita Federal.");
            }

            File.Move(caminhoPart, caminhoDestinoFinal, overwrite: true);
            return bytesBaixados;
        }
        catch
        {
            // Em caso de cancelamento ou falha de rede, descarta o arquivo parcial para não deixar lixo corrompido.
            RemoverArquivoSeExistir(caminhoPart);
            throw;
        }
    }

    private static bool ArquivoZipEstaIntegro(string caminhoArquivo, long? tamanhoEsperado)
    {
        if (string.IsNullOrWhiteSpace(caminhoArquivo) || !File.Exists(caminhoArquivo))
        {
            return false;
        }

        try
        {
            var info = new FileInfo(caminhoArquivo);
            if (info.Length <= 0)
            {
                return false;
            }

            if (tamanhoEsperado is > 0 && info.Length != tamanhoEsperado.Value)
            {
                return false;
            }

            using ZipArchive archive = ZipFile.OpenRead(caminhoArquivo);
            return archive.Entries.Any(e => e.Length > 0);
        }
        catch
        {
            return false;
        }
    }

    private static void RemoverArquivoSeExistir(string caminho)
    {
        try
        {
            if (File.Exists(caminho))
            {
                File.Delete(caminho);
            }
        }
        catch
        {
            // Ignora falha silenciosa na limpeza do temporário.
        }
    }

    private static bool CompetenciaAnoMesValida(string valor)
    {
        if (valor.Length != 7 || valor[4] != '-')
        {
            return false;
        }

        return int.TryParse(valor[..4], NumberStyles.None, CultureInfo.InvariantCulture, out int ano)
            && int.TryParse(valor[5..7], NumberStyles.None, CultureInfo.InvariantCulture, out int mes)
            && ano is >= 2000 and <= 2100
            && mes is >= 1 and <= 12;
    }

    private static HttpRequestMessage CriarRequisicaoGet(string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("User-Agent", UserAgentPadrao);
        return req;
    }

    private static HttpClient CriarHttpClientPadrao()
    {
        // Sem timeout global curto no HttpClient para suportar downloads longos de ~310 MB;
        // a etapa de descoberta aplica timeout dedicado por requisição via CancellationTokenSource.
        return new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    [GeneratedRegex(@"href\s*=\s*[""'](?:\.?\/)?(\d{4}-\d{2})\/[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexPastaReceita();

    [GeneratedRegex(@"href\s*=\s*[""'](?:\.?\/)?(\d{4}-\d{2}-\d{2})\/[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexPastaCasaDosDados();
}
