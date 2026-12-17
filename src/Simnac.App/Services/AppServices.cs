using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Simnac.Core.Data;
using Simnac.Core.Interfaces;
using Simnac.Core.Services;

namespace Simnac.App.Services;

/// <summary>
/// Composição centralizada de serviços da aplicação desktop.
/// </summary>
public static class AppServices
{
    public static nint MainWindowHandle { get; set; }
    public static Action<ElementTheme>? AplicarTemaCallback { get; set; }
    public static Action<string>? NavegarParaCallback { get; set; }

    public static FileLoggerService Logger { get; } = new();
    public static AppSettingsService Settings { get; } = new();
    public static FilePickerService FilePicker { get; } = new();
    public static WebViewScriptLoader ScriptLoader { get; } = new();
    public static WindowsNotificationService Notifications { get; } = new();
    public static AppUpdateService AppUpdater { get; } = new();

    public static ILoteImporter LoteImporter { get; } = new LoteImporterService();
    public static ITriagemOfflineService TriagemOffline { get; } = new DuckDbTriagemOfflineService();
    public static ICacheRepository CacheRepository { get; } = new SqliteCacheRepository();
    // Container DI para IHttpClientFactory (Diretriz [30] Dow DevSecOps).
    private static readonly IServiceProvider ServiceProvider = CriarServiceProvider();

    private static IServiceProvider CriarServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddHttpClient(BaseReceitaUpdaterService.NomeHttpClient, client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BaseReceitaUpdaterService.UserAgentPadrao);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        });

        return services.BuildServiceProvider();
    }

    public static IHttpClientFactory HttpClientFactory { get; } = ServiceProvider.GetRequiredService<IHttpClientFactory>();
    public static IBaseReceitaUpdaterService BaseReceitaUpdater { get; } = new BaseReceitaUpdaterService(CacheRepository, HttpClientFactory);
    public static ITeamSyncService TeamSync { get; } = new TeamSyncService(CacheRepository);
    public static IResultadoReceitaParser ResultadoParser { get; } = new ResultadoReceitaParser();
    public static IExportadorResultadosService Exportador { get; } = new ExportadorResultadosService();

    public static IOrquestradorTriagemService Orquestrador { get; } = new OrquestradorTriagemService(
        LoteImporter,
        TriagemOffline,
        CacheRepository);

    /// <summary>
    /// Associa uma nova pasta da equipe às configurações. Quando a pasta muda, limpa referências automáticas
    /// à base mensal e ao feed de atualizações da equipe anterior.
    /// </summary>
    public static void AssociarPastaEquipe(string? novaPasta)
    {
        AppUserSettings atual = Settings.Atual;
        string pastaAnterior = atual.PastaCompartilhadaEquipe?.Trim() ?? string.Empty;
        string pastaNova = novaPasta?.Trim() ?? string.Empty;

        if (!string.Equals(pastaAnterior, pastaNova, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(pastaAnterior))
            {
                if (CaminhoEstaDentroDe(atual.CaminhoBaseSimples, pastaAnterior))
                {
                    atual.CaminhoBaseSimples = string.Empty;
                }

                if (CaminhoEstaDentroDe(atual.OrigemAtualizacaoApp, pastaAnterior))
                {
                    atual.OrigemAtualizacaoApp = AppUpdateService.UrlPadraoGitHub;
                }
            }

            atual.PastaCompartilhadaEquipe = pastaNova;
            Settings.Salvar(atual);
        }
    }

    /// <summary>
    /// Executa sincronização e consolidação automática se o usuário tiver uma pasta SharePoint/OneDrive configurada.
    /// Também vincula automaticamente a base mensal mais recente em base_mensal\ e o feed em atualizacoes\ quando presentes.
    /// </summary>
    public static async Task<Simnac.Core.Models.ResultadoSincronizacaoEquipe?> SincronizarEquipeSeConfiguradoAsync(
        bool forcarConsolidacao = false,
        CancellationToken cancellationToken = default)
    {
        string pasta = Settings.Atual.PastaCompartilhadaEquipe;
        if (string.IsNullOrWhiteSpace(pasta) || !Directory.Exists(pasta))
        {
            return null;
        }

        try
        {
            // Reenvia automaticamente consultas que ficaram pendentes de publicação (ex.: offline/OneDrive bloqueado).
            await CacheRepository.InicializarAsync(cancellationToken);
            var pendentesPublicacao = await CacheRepository.ListarPublicacoesPendentesAsync(pasta, cancellationToken);
            if (pendentesPublicacao.Count > 0)
            {
                var pub = await TeamSync.PublicarConsultasAsync(pasta, pendentesPublicacao, cancellationToken: cancellationToken);
                if (pub.Publicado)
                {
                    await CacheRepository.RemoverPublicacoesPendentesAsync(
                        pasta,
                        pendentesPublicacao.Select(r => r.CnpjCompleto),
                        cancellationToken);
                    Logger.Info($"Publicação pendente reenviada com sucesso: {pub.Mensagem}");
                }
            }

            var res = await TeamSync.SincronizarEConsolidarAsync(
                pasta,
                forcarConsolidacao: forcarConsolidacao,
                cancellationToken: cancellationToken);

            bool alterouConfig = false;
            AppUserSettings atual = Settings.Atual;

            if (!string.IsNullOrWhiteSpace(res.CaminhoBaseMensalCompartilhada))
            {
                bool semBaseAtual = string.IsNullOrWhiteSpace(atual.CaminhoBaseSimples) || !File.Exists(atual.CaminhoBaseSimples);
                bool baseAtualDaEquipe = CaminhoEstaDentroDe(atual.CaminhoBaseSimples, pasta);
                bool compartilhadaMaisRecente = ArquivoBaseMensal.TentarExtrairCompetencia(res.CaminhoBaseMensalCompartilhada, out string compComp)
                    && (!ArquivoBaseMensal.TentarExtrairCompetencia(atual.CaminhoBaseSimples, out string compAtual)
                        || ArquivoBaseMensal.CompararCompetencias(compComp, compAtual) > 0);

                if (semBaseAtual || baseAtualDaEquipe || compartilhadaMaisRecente)
                {
                    if (!string.Equals(atual.CaminhoBaseSimples, res.CaminhoBaseMensalCompartilhada, StringComparison.OrdinalIgnoreCase))
                    {
                        atual.CaminhoBaseSimples = res.CaminhoBaseMensalCompartilhada;
                        alterouConfig = true;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(res.CaminhoAtualizacoesCompartilhado)
                && string.Equals(atual.OrigemAtualizacaoApp, AppUpdateService.UrlPadraoGitHub, StringComparison.OrdinalIgnoreCase))
            {
                atual.OrigemAtualizacaoApp = res.CaminhoAtualizacoesCompartilhado;
                alterouConfig = true;
            }

            if (alterouConfig)
            {
                Settings.Salvar(atual);
            }

            Logger.Info($"Sincronização de equipe: {res.Mensagem}");
            return res;
        }
        catch (Exception ex)
        {
            Logger.Erro("Erro na sincronização automática com a pasta compartilhada da equipe.", ex);
            return null;
        }
    }

    private static bool CaminhoEstaDentroDe(string? caminho, string? diretorioBase)
    {
        if (string.IsNullOrWhiteSpace(caminho) || string.IsNullOrWhiteSpace(diretorioBase))
        {
            return false;
        }

        try
        {
            string fullCaminho = Path.GetFullPath(caminho);
            string fullBase = Path.GetFullPath(diretorioBase).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return fullCaminho.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static ElementTheme ConverterTema(string? nomeTema) => nomeTema switch
    {
        "Light" => ElementTheme.Light,
        "Dark" => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
}
