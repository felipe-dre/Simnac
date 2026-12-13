using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace Simnac.App;

/// <summary>
/// Ponto de entrada explícito do WinUI 3 Unpackaged (DISABLE_XAML_GENERATED_MAIN)
/// para executar o bootstrap do Velopack antes da inicialização da interface gráfica.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // O Velopack precisa rodar antes do WinUI 3 para processar hooks de instalação,
        // criação de atalhos na Área de Trabalho/Menu Iniciar e reinício após atualização.
        VelopackApp.Build().Run();

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
