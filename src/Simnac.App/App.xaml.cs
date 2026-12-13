using Microsoft.UI.Xaml;

namespace Simnac.App;

/// <summary>
/// Ponto de entrada do aplicativo WinUI 3 Unpackaged (exclusivamente Microsoft.UI.Xaml).
/// </summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
