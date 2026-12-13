using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.Services;
using Simnac.App.Views;
using Windows.UI;
using WinRT.Interop;

namespace Simnac.App;

/// <summary>
/// Shell principal WinUI 3 com barra de título dedicada (evitando colisão de scrollbars com o botão X),
/// backdrop Mica, NavigationView e suporte dinâmico a tema Claro/Escuro.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppServices.MainWindowHandle = WindowNative.GetWindowHandle(this);
        AplicarIconeJanela();
        AppServices.Notifications.Inicializar();
        AppServices.AplicarTemaCallback = AplicarTema;
        AppServices.NavegarParaCallback = NavegarPara;
        AplicarTema(AppServices.ConverterTema(AppServices.Settings.Atual.TemaAplicacao));

        NavegarPara("dashboard");
    }

    private void AplicarIconeJanela()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "simnac.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }

    private void AplicarTema(ElementTheme tema)
    {
        RootContainer.RequestedTheme = tema;
        AtualizarCoresBotoesBarraDeTitulo(tema);
    }

    private void AtualizarCoresBotoesBarraDeTitulo(ElementTheme tema)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        AppWindowTitleBar titleBar = AppWindow.TitleBar;
        bool escuro = tema == ElementTheme.Dark ||
                      (tema == ElementTheme.Default && RootContainer.ActualTheme == ElementTheme.Dark);

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (escuro)
        {
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.ButtonHoverForegroundColor = Colors.White;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(30, 255, 255, 255);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(160, 255, 255, 255);
        }
        else
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 25, 25, 25);
            titleBar.ButtonHoverForegroundColor = Colors.Black;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(24, 0, 0, 0);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(150, 25, 25, 25);
        }
    }

    private void AlternarTemaRapido_Click(object sender, RoutedEventArgs e)
    {
        ElementTheme proximo = RootContainer.ActualTheme == ElementTheme.Dark
            ? ElementTheme.Light
            : ElementTheme.Dark;

        AplicarTema(proximo);
        AppUserSettings atual = AppServices.Settings.Atual;
        atual.TemaAplicacao = proximo == ElementTheme.Dark ? "Dark" : "Light";
        AppServices.Settings.Salvar(atual);
    }

    private void NavegarPara(string tag)
    {
        foreach (object item in NavView.MenuItems.Concat(NavView.FooterMenuItems))
        {
            if (item is NavigationViewItem navItem && string.Equals(navItem.Tag as string, tag, StringComparison.Ordinal))
            {
                NavView.SelectedItem = navItem;
                break;
            }
        }

        AbrirPagina(tag);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag)
        {
            AbrirPagina(tag);
        }
    }

    private void AbrirPagina(string tag)
    {
        Type? paginaDestino = tag switch
        {
            "dashboard" => typeof(DashboardPage),
            "triagem" => typeof(TriagemPage),
            "motor" => typeof(MotorWebViewPage),
            "cache" => typeof(CachePage),
            "ajuda" => typeof(AjudaPage),
            "configuracoes" => typeof(ConfiguracoesPage),
            _ => null
        };

        if (paginaDestino is not null && ContentFrame.CurrentSourcePageType != paginaDestino)
        {
            ContentFrame.Navigate(paginaDestino);
        }
    }
}
