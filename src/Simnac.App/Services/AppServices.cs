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
    public static IResultadoReceitaParser ResultadoParser { get; } = new ResultadoReceitaParser();
    public static IExportadorResultadosService Exportador { get; } = new ExportadorResultadosService();

    public static IOrquestradorTriagemService Orquestrador { get; } = new OrquestradorTriagemService(
        LoteImporter,
        TriagemOffline,
        CacheRepository);

    public static ElementTheme ConverterTema(string? nomeTema) => nomeTema switch
    {
        "Light" => ElementTheme.Light,
        "Dark" => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
}
