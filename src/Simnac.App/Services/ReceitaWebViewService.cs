using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.Services;

/// <summary>
/// Progresso emitido pelo motor WebView2 durante a execução da fila em Modo Copiloto.
/// </summary>
public sealed record ProgressoMotorWebView(
    int Processados,
    int Total,
    string CnpjAtual,
    string Mensagem,
    bool AguardandoCaptcha,
    string? StatusItemAtual = null,
    string? RazaoSocialAtual = null,
    TimeSpan? TempoRestanteEstimado = null);

/// <summary>
/// Motor da Camada 3 — Automação nativa via Microsoft Edge WebView2 em Modo Copiloto.
///
/// Regras críticas implementadas:
/// 1) Carrega seletores e JS exclusivamente dos arquivos externos em scripts/ (sem hardcode no binário).
/// 2) Remove o cookie ".AspNetCore.Mvc.CookieTempDataProvider" via CoreWebView2CookieManager entre consultas
///    para prevenir erro HTTP 431 (Request Header Fields Too Large).
/// 3) Aplica pausas aleatórias (jitter configurável, padrão 3s a 7s) entre requisições.
/// 4) Detecta hCaptcha, pausa automaticamente a fila, emite alerta sonoro/visual discreto e retoma
///    assim que o operador concluir a validação manual no próprio WebView2.
/// </summary>
public sealed class ReceitaWebViewService
{
    private const uint MbIconAsterisk = 0x00000040;
    private const int MaxTentativasConsulta = 3;
    private const int AtrasoRetentativaMs = 2000;
    private const int AtrasoPosSubmitMs = 1200;
    private const int TimeoutRespostaPortalSegundos = 35;
    private const int IntervaloPollingResultadoMs = 1000;
    private readonly WebViewScriptLoader _scriptLoader;
    private readonly ICacheRepository _cacheRepository;
    private readonly IResultadoReceitaParser _parser;
    private readonly FileLoggerService _logger;
    private readonly Random _random = new();

    public ReceitaWebViewService(
        WebViewScriptLoader scriptLoader,
        ICacheRepository cacheRepository,
        IResultadoReceitaParser parser,
        FileLoggerService logger)
    {
        _scriptLoader = scriptLoader;
        _cacheRepository = cacheRepository;
        _parser = parser;
        _logger = logger;
    }

    private static CoreWebView2Environment? _ambienteSemThrottling;

    public async Task ExecutarFilaAsync(
        WebView2 webView,
        long loteId,
        ConsultaQueueSettings settings,
        IProgress<ProgressoMotorWebView> progresso,
        CancellationToken cancellationToken)
    {
        // Desativa o congelamento do Chromium/WebView2 quando a janela do Windows é minimizada,
        // garantindo que a fila continue consultando normalmente em segundo plano.
        if (webView.CoreWebView2 is null)
        {
            _ambienteSemThrottling ??= await CoreWebView2Environment.CreateWithOptionsAsync(
                browserExecutableFolder: null,
                userDataFolder: Path.Combine(Simnac.Core.Data.SimnacStoragePaths.ObterDiretorioDadosUsuario(), "webview2"),
                options: new CoreWebView2EnvironmentOptions
                {
                    AdditionalBrowserArguments = "--disable-background-timer-throttling --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-features=CalculateNativeWinOcclusion"
                });
            await webView.EnsureCoreWebView2Async(_ambienteSemThrottling);
        }

        CoreWebView2 core = webView.CoreWebView2!;

        string scriptReceitaJs = await _scriptLoader.LerScriptReceitaAsync(cancellationToken);
        string selectorsJson = await _scriptLoader.LerSeletoresJsonAsync(cancellationToken);
        // Valida que selectors.json é um JSON bem-formado antes de injetá-lo no contexto JS do WebView2.
        using (JsonDocument.Parse(selectorsJson)) { }
        string portalUrl = ExtrairPortalUrl(selectorsJson);

        // Restringe navegações acidentais dentro do WebView2 aos domínios oficiais da Receita Federal e hCaptcha.
        core.NavigationStarting -= OnNavigationStartingRestrita;
        core.NavigationStarting += OnNavigationStartingRestrita;

        // Inclui pendentes, erros anteriores e eventuais itens interrompidos em consulta para nenhum CNPJ ficar para trás.
        IReadOnlyList<ItemFilaConsulta> todosLote =
            await _cacheRepository.ListarItensFilaPorLoteAsync(loteId, null, cancellationToken);
        List<ItemFilaConsulta> pendentes = todosLote
            .Where(i => i.StatusFila is StatusItemFila.Pendente or StatusItemFila.Erro or StatusItemFila.EmConsulta or StatusItemFila.AguardandoCaptcha)
            .ToList();

        int total = pendentes.Count;
        if (total == 0)
        {
            progresso.Report(new ProgressoMotorWebView(0, 0, "—", "Não há itens pendentes na fila deste lote.", false));
            return;
        }

        int processados = 0;
        var publicadosNestaSessao = new List<RegistroCacheEmpresa>();
        var cronometroFila = Stopwatch.StartNew();
        double mediaInicialSegundos = 4.0 + ((Math.Max(1, settings.PausaMinimaSegundos) + Math.Max(settings.PausaMinimaSegundos, settings.PausaMaximaSegundos)) / 2.0);

        TimeSpan CalcularEta(int concluidos)
        {
            int restantes = Math.Max(0, total - concluidos);
            double mediaSegundos = concluidos >= 1
                ? cronometroFila.Elapsed.TotalSeconds / concluidos
                : mediaInicialSegundos;
            return TimeSpan.FromSeconds(restantes * mediaSegundos);
        }

        foreach (ItemFilaConsulta item in pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int tentativaAtual = item.Tentativas + 1;
            progresso.Report(new ProgressoMotorWebView(
                processados, total, item.CnpjCompleto,
                $"Consultando CNPJ {item.CnpjCompleto} na Receita Federal...", false,
                StatusItemAtual: "Consultando...",
                TempoRestanteEstimado: CalcularEta(processados)));

            await _cacheRepository.AtualizarItemFilaAsync(
                item.Id,
                StatusItemFila.EmConsulta,
                item.StatusSimples,
                item.StatusIbsCbs,
                tentativaAtual,
                null,
                cancellationToken);

            bool consultadoComSucesso = false;
            Exception? ultimoErro = null;

            for (int retry = 1; retry <= MaxTentativasConsulta && !consultadoComSucesso; retry++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (retry > 1)
                    {
                        progresso.Report(new ProgressoMotorWebView(
                            processados, total, item.CnpjCompleto,
                            $"Tentando novamente CNPJ {item.CnpjCompleto} (tentativa {retry}/{MaxTentativasConsulta})...", false,
                            StatusItemAtual: $"Retentando ({retry}/{MaxTentativasConsulta})...",
                            TempoRestanteEstimado: CalcularEta(processados)));
                        await Task.Delay(AtrasoRetentativaMs, cancellationToken);
                    }

                    // Limpeza obrigatória do cookie TempDataProvider para evitar erro HTTP 431 em lotes longos.
                    if (AppServices.Settings.Atual.LimparCookieHttp431)
                    {
                        await LimparCookieTempDataProviderAsync(core, portalUrl);
                    }

                    await NavegarEAguardarCarregamentoAsync(core, portalUrl, cancellationToken);
                    await core.ExecuteScriptAsync(scriptReceitaJs);

                    // Preenche o CNPJ como string via script desacoplado.
                    string cnpjJson = JsonSerializer.Serialize(item.CnpjCompleto);
                    await core.ExecuteScriptAsync($"window.SimnacReceita.fillCnpj({cnpjJson}, {selectorsJson});");

                    // Verifica se o portal exige hCaptcha já antes do envio ou logo após o clique.
                    bool captchaInicial = await DetectarCaptchaAsync(core, selectorsJson);
                    if (!captchaInicial)
                    {
                        await core.ExecuteScriptAsync($"window.SimnacReceita.submitConsulta({selectorsJson});");
                        await Task.Delay(AtrasoPosSubmitMs, cancellationToken);
                    }

                    // Aguarda carregamento do resultado, pausando automaticamente no Modo Copiloto se houver hCaptcha.
                    bool alertaEmitido = false;
                    var inicioEspera = Stopwatch.StartNew();
                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        // Reinjeta o helper caso a submissão tenha causado reload completo da página.
                        await core.ExecuteScriptAsync(scriptReceitaJs);

                        if (await VerificarResultadoCarregadoAsync(core, selectorsJson))
                        {
                            break;
                        }

                        bool captchaPresente = await DetectarCaptchaAsync(core, selectorsJson);
                        if (captchaPresente && !alertaEmitido)
                        {
                            alertaEmitido = true;
                            if (AppServices.Settings.Atual.AlertaSonoroCaptcha)
                            {
                                EmitirAlertaSonoroDiscreto();
                            }
                            AppServices.Notifications.NotificarCaptchaNecessario(item.CnpjCompleto);
                            await _cacheRepository.AtualizarItemFilaAsync(
                                item.Id,
                                StatusItemFila.AguardandoCaptcha,
                                item.StatusSimples,
                                item.StatusIbsCbs,
                                tentativaAtual,
                                "Aguardando validação manual (hCaptcha) no Modo Copiloto.",
                                cancellationToken);

                            progresso.Report(new ProgressoMotorWebView(
                                processados, total, item.CnpjCompleto,
                                $"Verificação de segurança solicitada para {item.CnpjCompleto}. Confirme no portal abaixo para continuar automaticamente.",
                                true,
                                StatusItemAtual: "Verificação na tela",
                                TempoRestanteEstimado: CalcularEta(processados)));
                        }

                        // Se não há captcha e passou do limite sem resposta do portal, força nova tentativa limpa.
                        if (!alertaEmitido && inicioEspera.Elapsed.TotalSeconds > TimeoutRespostaPortalSegundos)
                        {
                            throw new TimeoutException("Tempo limite aguardando resposta do portal da Receita Federal.");
                        }

                        await Task.Delay(IntervaloPollingResultadoMs, cancellationToken);
                    }

                    // Expande automaticamente "+ Mais informações" para capturar Períodos Anteriores e Eventos Futuros.
                    await ExpandirMaisInformacoesSeDisponivelAsync(core, selectorsJson, cancellationToken);

                    string extractRaw = await core.ExecuteScriptAsync(
                        $"window.SimnacReceita.extractResult({selectorsJson});");

                    string textoPagina = ExtrairTextoResultado(extractRaw);
                    ResultadoConsultaPortal parsed = _parser.Interpretar(item.CnpjCompleto, textoPagina);

                    await _cacheRepository.AtualizarItemFilaAsync(
                        item.Id,
                        StatusItemFila.Concluido,
                        parsed.StatusSimples,
                        parsed.StatusIbsCbs,
                        tentativaAtual,
                        parsed.Observacao,
                        cancellationToken,
                        parsed.Detalhes);

                    var registroConsultado = new RegistroCacheEmpresa(
                        CnpjCompleto: item.CnpjCompleto,
                        CnpjBasico: item.CnpjBasico,
                        RazaoSocial: parsed.RazaoSocialDetectada ?? item.RazaoSocial,
                        StatusSimples: parsed.StatusSimples,
                        StatusIbsCbs: parsed.StatusIbsCbs,
                        Origem: OrigemResultado.PortalReceitaWebView,
                        UltimaVerificacaoUtc: parsed.ConsultadoEmUtc,
                        Observacao: parsed.Observacao,
                        Detalhes: parsed.Detalhes);

                    await _cacheRepository.SalvarCacheEmLoteAsync(new[] { registroConsultado }, cancellationToken);
                    publicadosNestaSessao.Add(registroConsultado);

                    consultadoComSucesso = true;
                    processados++;
                    string resumoCurto = parsed.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular
                        ? "IBS/CBS Regular"
                        : ExportadorResultadosService.TraduzirSimples(parsed.StatusSimples);

                    progresso.Report(new ProgressoMotorWebView(
                        processados, total, item.CnpjCompleto,
                        $"Concluído: {item.CnpjCompleto} — {ExportadorResultadosService.TraduzirSimples(parsed.StatusSimples)} | {ExportadorResultadosService.TraduzirIbsCbs(parsed.StatusIbsCbs)}",
                        false,
                        StatusItemAtual: resumoCurto,
                        RazaoSocialAtual: parsed.RazaoSocialDetectada ?? item.RazaoSocial,
                        TempoRestanteEstimado: CalcularEta(processados)));
                }
                catch (OperationCanceledException)
                {
                    await _cacheRepository.AtualizarItemFilaAsync(
                        item.Id,
                        StatusItemFila.Pendente,
                        item.StatusSimples,
                        item.StatusIbsCbs,
                        tentativaAtual,
                        "Pausado pelo operador.",
                        CancellationToken.None);

                    // Mesmo ao pausar, publica o que já foi consultado para a pasta compartilhada da equipe.
                    await PublicarEConsolidarEquipeAsync(publicadosNestaSessao);
                    throw;
                }
                catch (Exception ex)
                {
                    ultimoErro = ex;
                    _logger.Aviso($"Tentativa {retry}/3 falhou para CNPJ {item.CnpjCompleto}: {ex.Message}");
                }
            }

            if (!consultadoComSucesso)
            {
                _logger.Erro($"Erro persistente após 3 tentativas ao consultar CNPJ {item.CnpjCompleto} no WebView2.", ultimoErro);
                await _cacheRepository.AtualizarItemFilaAsync(
                    item.Id,
                    StatusItemFila.Erro,
                    item.StatusSimples,
                    item.StatusIbsCbs,
                    tentativaAtual,
                    ultimoErro?.Message ?? "Falha na consulta ao portal.",
                    cancellationToken);

                processados++;
                progresso.Report(new ProgressoMotorWebView(
                    processados, total, item.CnpjCompleto,
                    $"Erro em {item.CnpjCompleto}: {ultimoErro?.Message}", false,
                    StatusItemAtual: "Erro (será retentado)",
                    TempoRestanteEstimado: CalcularEta(processados)));
            }

            // Pausa humanizada com jitter entre consultas para evitar bloqueio por taxa.
            if (processados < total)
            {
                int minMs = Math.Max(1, settings.PausaMinimaSegundos) * 1000;
                int maxMs = Math.Max(minMs, settings.PausaMaximaSegundos * 1000);
                int esperaMs = _random.Next(minMs, maxMs + 1);

                progresso.Report(new ProgressoMotorWebView(
                    processados, total, item.CnpjCompleto,
                    $"Aguardando {esperaMs / 1000.0:F1}s antes da próxima consulta...",
                    false,
                    TempoRestanteEstimado: CalcularEta(processados)));

                await Task.Delay(esperaMs, cancellationToken);
            }
        }

        cronometroFila.Stop();
        await PublicarEConsolidarEquipeAsync(publicadosNestaSessao);
        AppServices.Notifications.NotificarConsultasConcluidas(processados, total, cronometroFila.Elapsed);

        progresso.Report(new ProgressoMotorWebView(
            processados, total, "—",
            $"Consultas concluídas! {processados:N0} de {total:N0} empresa(s) verificada(s). Sua planilha já pode ser exportada.", false,
            TempoRestanteEstimado: TimeSpan.Zero));
    }

    private static void OnNavigationStartingRestrita(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Uri) || args.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri? uri))
        {
            string host = uri.Host;
            bool permitido = host.EndsWith(".receita.fazenda.gov.br", StringComparison.OrdinalIgnoreCase)
                          || host.Equals("receita.fazenda.gov.br", StringComparison.OrdinalIgnoreCase)
                          || host.EndsWith(".hcaptcha.com", StringComparison.OrdinalIgnoreCase)
                          || host.Equals("hcaptcha.com", StringComparison.OrdinalIgnoreCase);

            if (!permitido)
            {
                args.Cancel = true;
            }
        }
    }

    private static async Task PublicarEConsolidarEquipeAsync(List<RegistroCacheEmpresa> registros)
    {
        string pastaEquipe = AppServices.Settings.Atual.PastaCompartilhadaEquipe;
        if (string.IsNullOrWhiteSpace(pastaEquipe) || registros.Count == 0)
        {
            return;
        }

        try
        {
            if (Directory.Exists(pastaEquipe))
            {
                var pub = await AppServices.TeamSync.PublicarConsultasAsync(pastaEquipe, registros);
                if (pub.Publicado)
                {
                    await AppServices.SincronizarEquipeSeConfiguradoAsync(forcarConsolidacao: false);
                    return;
                }
            }

            // Pasta offline ou bloqueada no momento: guarda na fila local SQLite para reenvio automático na próxima sincronização.
            await AppServices.CacheRepository.EnfileirarPublicacaoPendenteAsync(pastaEquipe, registros);
            AppServices.Logger.Info($"{registros.Count} consulta(s) salva(s) na fila local pendente de publicação para a equipe.");
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Falha ao publicar na pasta da equipe; enfileirando localmente para reenvio posterior.", ex);
            try
            {
                await AppServices.CacheRepository.EnfileirarPublicacaoPendenteAsync(pastaEquipe, registros);
            }
            catch
            {
                // Ignora falha secundária de persistência.
            }
        }
    }

    private static async Task LimparCookieTempDataProviderAsync(CoreWebView2 core, string portalUrl)
    {
        CoreWebView2CookieManager cookieManager = core.CookieManager;
        IReadOnlyList<CoreWebView2Cookie> cookies = await cookieManager.GetCookiesAsync(portalUrl);

        foreach (CoreWebView2Cookie cookie in cookies)
        {
            if (cookie.Name.Equals(WebViewScriptLoader.CookieTempDataProviderName, StringComparison.OrdinalIgnoreCase))
            {
                cookieManager.DeleteCookie(cookie);
            }
        }
    }

    private static Task NavegarEAguardarCarregamentoAsync(
        CoreWebView2 core,
        string url,
        CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            sender.NavigationCompleted -= OnCompleted;
            tcs.TrySetResult(args.IsSuccess);
        }

        core.NavigationCompleted += OnCompleted;
        using CancellationTokenRegistration reg = cancellationToken.Register(() =>
        {
            core.NavigationCompleted -= OnCompleted;
            tcs.TrySetCanceled(cancellationToken);
        });

        core.Navigate(url);
        return tcs.Task;
    }

    private static async Task<bool> DetectarCaptchaAsync(CoreWebView2 core, string selectorsJson)
    {
        string raw = await core.ExecuteScriptAsync($"window.SimnacReceita.detectCaptcha({selectorsJson});");
        using JsonDocument doc = JsonDocument.Parse(raw);
        return doc.RootElement.TryGetProperty("captchaDetected", out JsonElement prop) && prop.GetBoolean();
    }

    private static async Task<bool> VerificarResultadoCarregadoAsync(CoreWebView2 core, string selectorsJson)
    {
        string raw = await core.ExecuteScriptAsync($"window.SimnacReceita.hasResultLoaded({selectorsJson});");
        using JsonDocument doc = JsonDocument.Parse(raw);
        return doc.RootElement.TryGetProperty("loaded", out JsonElement prop) && prop.GetBoolean();
    }

    private static async Task ExpandirMaisInformacoesSeDisponivelAsync(
        CoreWebView2 core,
        string selectorsJson,
        CancellationToken cancellationToken)
    {
        string raw = await core.ExecuteScriptAsync($"window.SimnacReceita.expandMoreInfo({selectorsJson});");
        using JsonDocument doc = JsonDocument.Parse(raw);
        bool clicou = doc.RootElement.TryGetProperty("clicked", out JsonElement clickedProp) && clickedProp.GetBoolean();
        if (!clicou)
        {
            return;
        }

        // Aguarda até 1,5s para os blocos de Períodos Anteriores e Eventos Futuros aparecerem no DOM.
        for (int tentativa = 0; tentativa < 6; tentativa++)
        {
            await Task.Delay(250, cancellationToken);
            string checkRaw = await core.ExecuteScriptAsync($"window.SimnacReceita.hasMoreInfoLoaded({selectorsJson});");
            using JsonDocument checkDoc = JsonDocument.Parse(checkRaw);
            if (checkDoc.RootElement.TryGetProperty("loaded", out JsonElement loadedProp) && loadedProp.GetBoolean())
            {
                break;
            }
        }
    }

    private static string ExtrairTextoResultado(string rawJson)
    {
        using JsonDocument doc = JsonDocument.Parse(rawJson);
        if (doc.RootElement.TryGetProperty("rawText", out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private static string ExtrairPortalUrl(string selectorsJson)
    {
        using JsonDocument doc = JsonDocument.Parse(selectorsJson);
        if (doc.RootElement.TryGetProperty("portalUrl", out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            string? url = prop.GetString();
            if (!string.IsNullOrWhiteSpace(url))
            {
                return url;
            }
        }

        return "https://consopt.www8.receita.fazenda.gov.br/consultaoptantes";
    }

    private static void EmitirAlertaSonoroDiscreto()
    {
        try
        {
            _ = MessageBeep(MbIconAsterisk);
        }
        catch
        {
            // Ignora em ambientes sem dispositivo de áudio ativo.
        }
    }

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint uType);
}
