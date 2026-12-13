using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Simnac.App.Services;
using Simnac.App.ViewModels;

namespace Simnac.App.Views;

/// <summary>
/// Tela do Motor WebView2 em Modo Copiloto integrada ao ReceitaWebViewService e painel Fila ao Vivo.
/// </summary>
public sealed partial class MotorWebViewPage : Page
{
    private readonly ReceitaWebViewService _motorService;
    private CancellationTokenSource? _filaCts;

    public MotorWebViewViewModel ViewModel { get; } = new();

    public MotorWebViewPage()
    {
        InitializeComponent();
        _motorService = new ReceitaWebViewService(
            AppServices.ScriptLoader,
            AppServices.CacheRepository,
            AppServices.ResultadoParser,
            AppServices.Logger);
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.CarregarLotesAsync();
    }

    private async void LoteCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await ViewModel.CarregarFilaAoVivoAsync();
    }

    private async void IniciarFila_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.EmExecucao)
        {
            return;
        }

        long? loteId = ViewModel.ObterLoteSelecionadoId();
        if (!loteId.HasValue)
        {
            ViewModel.StatusMotor = "Selecione um lote triado antes de iniciar a fila.";
            return;
        }

        _filaCts?.Dispose();
        _filaCts = new CancellationTokenSource();
        ViewModel.EmExecucao = true;

        var progresso = new Progress<ProgressoMotorWebView>(p =>
        {
            ViewModel.AtualizarProgresso(p.Processados, p.Total, p.CnpjAtual, p.Mensagem, p.AguardandoCaptcha);
            _ = ViewModel.CarregarFilaAoVivoAsync();
        });

        try
        {
            await _motorService.ExecutarFilaAsync(
                ReceitaWebView,
                loteId.Value,
                AppServices.Settings.Atual.ParaQueueSettings(),
                progresso,
                _filaCts.Token);
        }
        catch (OperationCanceledException)
        {
            ViewModel.AguardandoCaptcha = false;
            ViewModel.StatusMotor = "Fila pausada pelo operador. Você pode retomar a qualquer momento.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Falha inesperada na execução do Motor WebView2.", ex);
            ViewModel.AguardandoCaptcha = false;
            ViewModel.StatusMotor = $"Erro no motor WebView2: {ex.Message}";
        }
        finally
        {
            ViewModel.EmExecucao = false;
            await ViewModel.CarregarFilaAoVivoAsync();
        }
    }

    private void PararFila_Click(object sender, RoutedEventArgs e)
    {
        if (_filaCts is not null && !_filaCts.IsCancellationRequested)
        {
            _filaCts.Cancel();
        }
    }
}
