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
}
