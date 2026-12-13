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
}
