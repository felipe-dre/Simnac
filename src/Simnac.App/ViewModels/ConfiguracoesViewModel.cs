using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;
using Windows.ApplicationModel.DataTransfer;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da tela de Configurações (padrão Windows 11 Settings: base pública da Receita Federal,
/// triagem, anti-bloqueio, tema e caminhos locais).
/// Autor: Felipe S — 2026-12-13
/// </summary>
public partial class ConfiguracoesViewModel : ObservableObject
{
    private static readonly string[] Temas = { "Default", "Light", "Dark" };
    private CancellationTokenSource? _downloadBaseCts;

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

    // --- Gerenciamento da Base Pública Simples.zip ---

    [ObservableProperty]
    private string _competenciaBaseLocal = "Não baixada";

    [ObservableProperty]
    private string _ultimaAtualizacaoBaseTexto = "Nunca atualizada";

    [ObservableProperty]
    private string _statusBaseTexto = "Aguardando verificação";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PodeIniciarDownload))]
    private bool _emDownloadBase;

    [ObservableProperty]
    private bool? _forcarNovaAtualizacao = false;

    [ObservableProperty]
    private double _progressoBasePercentual;

    [ObservableProperty]
    private bool _progressoBaseIndeterminado;

    [ObservableProperty]
    private string _servidorAtivoTexto = "—";

    [ObservableProperty]
    private string _detalhesDownloadTexto = "Clique em 'Verificar e Baixar Base' para buscar a competência mais recente.";

    [ObservableProperty]
    private bool _possuiErroBase;

    [ObservableProperty]
    private string _mensagemErroBase = string.Empty;

    public bool PodeIniciarDownload => !EmDownloadBase;

    public string CaminhoBancoLocal => SimnacStoragePaths.ObterCaminhoBancoCache();
    public string CaminhoPastaLogs => Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "logs");

    public async Task CarregarStatusBaseLocalAsync()
    {
        try
        {
            RegistroBaseReceitaLocal? local = await AppServices.BaseReceitaUpdater.ObterBaseLocalAsync();
            if (local is null)
            {
                CompetenciaBaseLocal = "Não baixada";
                UltimaAtualizacaoBaseTexto = "Nunca atualizada";
                StatusBaseTexto = "Sem base local";
                return;
            }

            bool existeEmDisco = File.Exists(local.CaminhoArquivo);
            CompetenciaBaseLocal = local.Competencia;
            UltimaAtualizacaoBaseTexto = $"{local.BaixadoEmUtc.ToLocalTime():dd/MM/yyyy HH:mm} ({BaseReceitaUpdaterService.FormatarNomeFonte(local.Fonte)})";
            StatusBaseTexto = existeEmDisco ? "Atualizada (local)" : "Arquivo ausente — baixe novamente";
            ServidorAtivoTexto = BaseReceitaUpdaterService.FormatarNomeFonte(local.Fonte);

            if (existeEmDisco && string.IsNullOrWhiteSpace(CaminhoBaseSimples))
            {
                CaminhoBaseSimples = local.CaminhoArquivo;
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao ler metadados locais da base Simples.zip.", ex);
        }
    }

    [RelayCommand]
    private async Task VerificarEBaixarBaseAsync()
    {
        if (EmDownloadBase)
        {
            return;
        }

        _downloadBaseCts?.Dispose();
        _downloadBaseCts = new CancellationTokenSource();

        EmDownloadBase = true;
        PossuiErroBase = false;
        MensagemErroBase = string.Empty;
        ProgressoBasePercentual = 0;
        ProgressoBaseIndeterminado = true;
        StatusBaseTexto = "Verificando...";
        DetalhesDownloadTexto = "Consultando competência mais recente na Receita Federal...";

        var progresso = new Progress<BaseDownloadProgress>(p =>
        {
            ServidorAtivoTexto = BaseReceitaUpdaterService.FormatarNomeFonte(p.Fonte);
            ProgressoBaseIndeterminado = p.TotalBytes is null or <= 0 && p.PercentualConcluido <= 0;
            ProgressoBasePercentual = p.PercentualConcluido;

            if (p.TotalBytes is > 0)
            {
                double baixadoMb = p.BytesBaixados / (1024.0 * 1024.0);
                double totalMb = p.TotalBytes.Value / (1024.0 * 1024.0);
                double velMb = p.VelocidadeBytesPorSegundo / (1024.0 * 1024.0);
                string velTexto = velMb > 0.01 ? $" • {velMb.ToString("F1", CultureInfo.InvariantCulture)} MB/s" : string.Empty;
                DetalhesDownloadTexto = $"{baixadoMb.ToString("F1", CultureInfo.InvariantCulture)} MB / {totalMb.ToString("F1", CultureInfo.InvariantCulture)} MB ({p.PercentualConcluido.ToString("F1", CultureInfo.InvariantCulture)}%){velTexto}";
            }
            else if (p.BytesBaixados > 0)
            {
                double baixadoMb = p.BytesBaixados / (1024.0 * 1024.0);
                DetalhesDownloadTexto = $"{baixadoMb.ToString("F1", CultureInfo.InvariantCulture)} MB baixados • {p.MensagemStatus}";
            }
            else
            {
                DetalhesDownloadTexto = p.MensagemStatus;
            }
        });

        try
        {
            ResultadoAtualizacaoBase resultado = await AppServices.BaseReceitaUpdater.VerificarEBaixarAsync(
                forcarAtualizacao: ForcarNovaAtualizacao == true,
                progresso: progresso,
                cancellationToken: _downloadBaseCts.Token);

            RegistroBaseReceitaLocal reg = resultado.RegistroLocal;
            CompetenciaBaseLocal = reg.Competencia;
            UltimaAtualizacaoBaseTexto = $"{reg.BaixadoEmUtc.ToLocalTime():dd/MM/yyyy HH:mm} ({BaseReceitaUpdaterService.FormatarNomeFonte(reg.Fonte)})";
            ServidorAtivoTexto = BaseReceitaUpdaterService.FormatarNomeFonte(reg.Fonte);
            StatusBaseTexto = "Atualizada";
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 100;
            DetalhesDownloadTexto = resultado.Mensagem;
            ForcarNovaAtualizacao = false;

            // Atualiza automaticamente o caminho padrão da base para uso imediato na Triagem Offline.
            CaminhoBaseSimples = reg.CaminhoArquivo;
            AppUserSettings atual = AppServices.Settings.Atual;
            atual.CaminhoBaseSimples = reg.CaminhoArquivo;
            AppServices.Settings.Salvar(atual);

            AppServices.Logger.Info(resultado.Mensagem);
        }
        catch (OperationCanceledException)
        {
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 0;
            StatusBaseTexto = "Cancelado";
            DetalhesDownloadTexto = "Download cancelado pelo operador. Nenhum arquivo parcial foi mantido.";
            AppServices.Logger.Info("Download da base Simples.zip cancelado pelo usuário.");
        }
        catch (Exception ex)
        {
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 0;
            StatusBaseTexto = "Erro de rede";
            PossuiErroBase = true;
            MensagemErroBase = $"Não foi possível concluir a atualização da base: {ex.Message}";
            DetalhesDownloadTexto = "Verifique a conexão de rede ou tente novamente em instantes.";
            AppServices.Logger.Erro("Falha ao atualizar base Simples.zip.", ex);
        }
        finally
        {
            EmDownloadBase = false;
        }
    }

    [RelayCommand]
    private void CancelarDownloadBase()
    {
        if (_downloadBaseCts is not null && !_downloadBaseCts.IsCancellationRequested)
        {
            DetalhesDownloadTexto = "Cancelando transferência...";
            _downloadBaseCts.Cancel();
        }
    }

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
