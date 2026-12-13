using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.ViewModels;

namespace Simnac.App.Views;

public sealed partial class TriagemPage : Page
{
    public TriagemViewModel ViewModel { get; } = new();

    public TriagemPage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.CarregarEstadoBaseLocalAsync();
    }
}
