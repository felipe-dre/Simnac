using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.ViewModels;

namespace Simnac.App.Views;

public sealed partial class DashboardPage : Page
{
    public DashboardViewModel ViewModel { get; } = new();

    public DashboardPage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.CarregarAsync();
    }
}
