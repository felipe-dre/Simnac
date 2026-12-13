using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.Services;

namespace Simnac.App.Views;

/// <summary>
/// Tela didática de Ajuda explicando o fluxo contábil, a base mensal Simples.zip,
/// IBS/CBS, verificação de segurança e personalização de planilhas.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed partial class AjudaPage : Page
{
    public AjudaPage()
    {
        InitializeComponent();
    }

    private void IrParaAnalise_Click(object sender, RoutedEventArgs e)
    {
        AppServices.NavegarParaCallback?.Invoke("triagem");
    }

    private void IrParaConfiguracoes_Click(object sender, RoutedEventArgs e)
    {
        AppServices.NavegarParaCallback?.Invoke("configuracoes");
    }
}
