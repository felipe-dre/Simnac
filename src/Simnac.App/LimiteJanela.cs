using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinRT.Interop;

namespace Simnac.App;

/// <summary>
/// Aplica limite mínimo de tamanho à janela principal ajustado à escala DPI e à área útil do monitor,
/// evitando cortes de layout em telas menores ou com zoom elevado.
/// </summary>
public static class LimiteJanela
{
    private const int LarguraMinimaLogica = 980;
    private const int AlturaMinimaLogica = 640;

    public static void Aplicar(Window window)
    {
        nint hwnd = WindowNative.GetWindowHandle(window);
        AppWindow appWindow = window.AppWindow;

        (int minW, int minH) = CalcularTamanhoMinimoFisico(hwnd, appWindow);

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = minW;
            presenter.PreferredMinimumHeight = minH;
        }

        // Garante que o tamanho inicial também respeite o mínimo e caiba na área útil.
        SizeInt32 atual = appWindow.Size;
        DisplayArea? area = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
        int maxW = area?.WorkArea.Width ?? atual.Width;
        int maxH = area?.WorkArea.Height ?? atual.Height;

        int novaLargura = Math.Clamp(atual.Width, Math.Min(minW, maxW), maxW);
        int novaAltura = Math.Clamp(atual.Height, Math.Min(minH, maxH), maxH);
        if (novaLargura != atual.Width || novaAltura != atual.Height)
        {
            appWindow.Resize(new SizeInt32(novaLargura, novaAltura));
        }
    }

    private static (int Largura, int Altura) CalcularTamanhoMinimoFisico(nint hwnd, AppWindow appWindow)
    {
        double escala = ObterEscalaDpi(hwnd);
        int minW = (int)Math.Round(LarguraMinimaLogica * escala);
        int minH = (int)Math.Round(AlturaMinimaLogica * escala);

        DisplayArea? area = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
        if (area is not null)
        {
            minW = Math.Min(minW, Math.Max(640, area.WorkArea.Width - 32));
            minH = Math.Min(minH, Math.Max(480, area.WorkArea.Height - 32));
        }

        return (minW, minH);
    }

    private static double ObterEscalaDpi(nint hwnd)
    {
        try
        {
            uint dpi = GetDpiForWindow(hwnd);
            if (dpi >= 96)
            {
                return dpi / 96.0;
            }
        }
        catch
        {
            // Fallback para escala 1.0 se a API não estiver disponível.
        }

        return 1.0;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
