using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.ViewModels;

namespace Simnac.App.Views;

public sealed partial class ConfiguracoesPage : Page
{
    public ConfiguracoesViewModel ViewModel { get; } = new();

    public ConfiguracoesPage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.CarregarStatusBaseLocalAsync();
    }

    private async void AtualizarCamposPortal_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.AtualizarCamposPortalAsync(CalibradorWebView);
    }
}
