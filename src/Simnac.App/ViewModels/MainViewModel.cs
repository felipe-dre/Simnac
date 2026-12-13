using CommunityToolkit.Mvvm.ComponentModel;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da janela principal (NavigationView e cabeçalho).
/// </summary>
public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private string _tituloSecaoAtual = "Dashboard";

    [ObservableProperty]
    private string _statusGlobal = "Pronto";
}
