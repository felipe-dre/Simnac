using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.Services;
using Simnac.App.Views;
using WinRT.Interop;

namespace Simnac.App;

/// <summary>
/// Shell principal WinUI 3 com backdrop Mica, NavigationView e suporte dinâmico a tema Claro/Escuro.
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;

        AppServices.MainWindowHandle = WindowNative.GetWindowHandle(this);
        AplicarIconeJanela();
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
    }

    private void AlternarTemaRapido_Click(object sender, RoutedEventArgs e)
    {
        ElementTheme proximo = RootContainer.RequestedTheme == ElementTheme.Dark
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
