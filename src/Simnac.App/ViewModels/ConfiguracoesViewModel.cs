using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Data;
using Windows.ApplicationModel.DataTransfer;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da tela de Configurações (padrão Windows 11 Settings: triagem, anti-bloqueio, tema e caminhos locais).
/// </summary>
public partial class ConfiguracoesViewModel : ObservableObject
{
    private static readonly string[] Temas = { "Default", "Light", "Dark" };

    [ObservableProperty]
    private string _caminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;

    [ObservableProperty]
    private double _diasValidadeCache = AppServices.Settings.Atual.DiasValidadeCache;

    [ObservableProperty]
    private double _pausaMinimaSegundos = AppServices.Settings.Atual.PausaMinimaSegundos;

    [ObservableProperty]
    private double _pausaMaximaSegundos = AppServices.Settings.Atual.PausaMaximaSegundos;

    [ObservableProperty]
    private bool _consultarNaoEncontrados = AppServices.Settings.Atual.ConsultarNaoEncontradosNaBaseOffline;

    [ObservableProperty]
    private bool _limparCookieHttp431 = AppServices.Settings.Atual.LimparCookieHttp431;

    [ObservableProperty]
    private bool _alertaSonoroCaptcha = AppServices.Settings.Atual.AlertaSonoroCaptcha;

    [ObservableProperty]
    private int _indiceTemaSelecionado = Array.IndexOf(Temas, AppServices.Settings.Atual.TemaAplicacao) is >= 0 and int idx ? idx : 0;

    [ObservableProperty]
    private string _mensagemFeedback = string.Empty;

    public string CaminhoBancoLocal => SimnacStoragePaths.ObterCaminhoBancoCache();
    public string CaminhoPastaLogs => Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "logs");

    [RelayCommand]
    private async Task SelecionarBasePadraoAsync()
    {
        string? caminho = await AppServices.FilePicker.SelecionarArquivoEntradaAsync(
            new[] { ".zip", ".parquet", ".csv" });

        if (!string.IsNullOrWhiteSpace(caminho))
        {
            CaminhoBaseSimples = caminho;
        }
    }

    [RelayCommand]
    private void CopiarCaminhoBanco() => CopiarParaAreaTransferencia(CaminhoBancoLocal);

    [RelayCommand]
    private void CopiarCaminhoLogs() => CopiarParaAreaTransferencia(CaminhoPastaLogs);

    [RelayCommand]
    private void Salvar()
    {
        int min = Math.Max(1, (int)Math.Round(PausaMinimaSegundos));
        int max = Math.Max(min, (int)Math.Round(PausaMaximaSegundos));
        int validade = Math.Clamp((int)Math.Round(DiasValidadeCache), 1, 365);
        string tema = IndiceTemaSelecionado >= 0 && IndiceTemaSelecionado < Temas.Length
            ? Temas[IndiceTemaSelecionado]
            : "Default";

        PausaMinimaSegundos = min;
        PausaMaximaSegundos = max;
        DiasValidadeCache = validade;

        var novo = new AppUserSettings
        {
            CaminhoBaseSimples = CaminhoBaseSimples.Trim(),
            DiasValidadeCache = validade,
            PausaMinimaSegundos = min,
            PausaMaximaSegundos = max,
            ConsultarNaoEncontradosNaBaseOffline = ConsultarNaoEncontrados,
            LimparCookieHttp431 = LimparCookieHttp431,
            AlertaSonoroCaptcha = AlertaSonoroCaptcha,
            TemaAplicacao = tema
        };

        AppServices.Settings.Salvar(novo);
        AppServices.AplicarTemaCallback?.Invoke(AppServices.ConverterTema(tema));
        MensagemFeedback = "Configurações salvas. As alterações serão aplicadas no próximo lote.";
    }

    private void CopiarParaAreaTransferencia(string texto)
    {
        var package = new DataPackage();
        package.SetText(texto);
        Clipboard.SetContent(package);
        MensagemFeedback = $"Caminho copiado: {texto}";
    }
}
