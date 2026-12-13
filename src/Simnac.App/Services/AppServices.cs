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
    public static IBaseReceitaUpdaterService BaseReceitaUpdater { get; } = new BaseReceitaUpdaterService(CacheRepository);
    public static ITeamSyncService TeamSync { get; } = new TeamSyncService(CacheRepository);
    public static IResultadoReceitaParser ResultadoParser { get; } = new ResultadoReceitaParser();
    public static IExportadorResultadosService Exportador { get; } = new ExportadorResultadosService();

    public static IOrquestradorTriagemService Orquestrador { get; } = new OrquestradorTriagemService(
        LoteImporter,
        TriagemOffline,
        CacheRepository);

    /// <summary>
    /// Executa sincronização e consolidação automática se o usuário tiver uma pasta SharePoint/OneDrive configurada.
    /// Também vincula automaticamente base_mensal\Simples.zip e atualizacoes\ quando presentes na pasta da equipe.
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
            var res = await TeamSync.SincronizarEConsolidarAsync(
                pasta,
                forcarConsolidacao: forcarConsolidacao,
                cancellationToken: cancellationToken);

            bool alterouConfig = false;
            AppUserSettings atual = Settings.Atual;

            if (!string.IsNullOrWhiteSpace(res.CaminhoBaseMensalCompartilhada)
                && string.IsNullOrWhiteSpace(atual.CaminhoBaseSimples))
            {
                atual.CaminhoBaseSimples = res.CaminhoBaseMensalCompartilhada;
                alterouConfig = true;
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

    public static ElementTheme ConverterTema(string? nomeTema) => nomeTema switch
    {
        "Light" => ElementTheme.Light,
        "Dark" => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
}
