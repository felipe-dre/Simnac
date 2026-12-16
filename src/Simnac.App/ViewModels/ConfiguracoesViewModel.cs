using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;
using Velopack;
using Windows.ApplicationModel.DataTransfer;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da tela de Configurações em Abas:
/// 1) Geral e Base da Receita; 2) Personalizar Planilha (Colunas do Relatório); 3) Avançado (Opções Técnicas).
/// Autor: Felipe S — 2026-12-13
/// </summary>
public partial class ConfiguracoesViewModel : ObservableObject
{
    private static readonly string[] Temas = { "Default", "Light", "Dark" };
    private CancellationTokenSource? _downloadBaseCts;
    private UpdateInfo? _atualizacaoAppPendente;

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

    // --- Atualização Automática do Aplicativo (Velopack) ---

    [ObservableProperty]
    private string _versaoAtualApp = AppServices.AppUpdater.ObterVersaoAtualTexto();

    [ObservableProperty]
    private string _statusAtualizacaoApp = "Clique em 'Verificar Atualizações' para checar se há nova versão do Simnac.";

    [ObservableProperty]
    private string _origemAtualizacaoApp = AppServices.Settings.Atual.OrigemAtualizacaoApp;

    [ObservableProperty]
    private bool _emAtualizacaoApp;

    [ObservableProperty]
    private bool _possuiAtualizacaoAppDisponivel;

    [ObservableProperty]
    private double _progressoAtualizacaoApp;

    // --- Pasta Compartilhada da Equipe (SharePoint / OneDrive) ---

    [ObservableProperty]
    private string _pastaCompartilhadaEquipe = AppServices.Settings.Atual.PastaCompartilhadaEquipe;

    [ObservableProperty]
    private string _statusSincronizacaoEquipe = string.IsNullOrWhiteSpace(AppServices.Settings.Atual.PastaCompartilhadaEquipe)
        ? "Modo individual (nenhuma pasta do SharePoint/OneDrive conectada)."
        : "Conectado à pasta compartilhada da equipe.";

    [ObservableProperty]
    private bool _emSincronizacaoEquipe;

    // --- Gerenciamento da Base Mensal da Receita (Simples.zip) ---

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
    private string _detalhesDownloadTexto = "Clique em 'Verificar e Baixar Base' para buscar a competência mais recente da Receita Federal.";

    [ObservableProperty]
    private bool _possuiErroBase;

    [ObservableProperty]
    private string _mensagemErroBase = string.Empty;

    // --- Personalização das Colunas do Relatório (CheckBox usa bool? no WinUI 3) ---

    [ObservableProperty] private bool? _colCnpjCompleto;
    [ObservableProperty] private bool? _colCnpjBasico;
    [ObservableProperty] private bool? _colRazaoSocial;
    [ObservableProperty] private bool? _colSituacaoSimples;
    [ObservableProperty] private bool? _colSituacaoSimei;
    [ObservableProperty] private bool? _colResumoIbsCbs;
    [ObservableProperty] private bool? _colSituacaoIbs;
    [ObservableProperty] private bool? _colSituacaoCbs;
    [ObservableProperty] private bool? _colPeriodosAnterioresSimples;
    [ObservableProperty] private bool? _colPeriodosAnterioresSimei;
    [ObservableProperty] private bool? _colPeriodosAnterioresIbsCbs;
    [ObservableProperty] private bool? _colEventosFuturosSimples;
    [ObservableProperty] private bool? _colEventosFuturosSimei;
    [ObservableProperty] private bool? _colEventosFuturosIbsCbs;
    [ObservableProperty] private bool? _colPeriodosMeiTac;
    [ObservableProperty] private bool? _colOrigemOuSituacao;
    [ObservableProperty] private bool? _colObservacao;
    [ObservableProperty] private bool? _colDataAtualizacao;

    [ObservableProperty]
    private bool _emCalibracaoPortal;

    [ObservableProperty]
    private string _statusCalibracaoPortal = "Usando mapeamento padrão de campos do portal da Receita Federal.";

    [ObservableProperty]
    private string _detalhesSeletoresPortal = string.Empty;

    public bool PodeCalibrarPortal => !EmCalibracaoPortal;

    public bool PodeIniciarDownload => !EmDownloadBase;

    public string CaminhoBancoLocal => SimnacStoragePaths.ObterCaminhoBancoCache();
    public string CaminhoPastaLogs => Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "logs");

    public ConfiguracoesViewModel()
    {
        CarregarColunas(AppServices.Settings.Atual.ColunasExportacao ?? new ExportacaoColunasConfig());
    }

    private void CarregarColunas(ExportacaoColunasConfig c)
    {
        ColCnpjCompleto = c.IncluirCnpjCompleto;
        ColCnpjBasico = c.IncluirCnpjBasico;
        ColRazaoSocial = c.IncluirRazaoSocial;
        ColSituacaoSimples = c.IncluirSituacaoSimples;
        ColSituacaoSimei = c.IncluirSituacaoSimei;
        ColResumoIbsCbs = c.IncluirResumoIbsCbs;
        ColSituacaoIbs = c.IncluirSituacaoIbs;
        ColSituacaoCbs = c.IncluirSituacaoCbs;
        ColPeriodosAnterioresSimples = c.IncluirPeriodosAnterioresSimples;
        ColPeriodosAnterioresSimei = c.IncluirPeriodosAnterioresSimei;
        ColPeriodosAnterioresIbsCbs = c.IncluirPeriodosAnterioresIbsCbs;
        ColEventosFuturosSimples = c.IncluirEventosFuturosSimples;
        ColEventosFuturosSimei = c.IncluirEventosFuturosSimei;
        ColEventosFuturosIbsCbs = c.IncluirEventosFuturosIbsCbs;
        ColPeriodosMeiTac = c.IncluirPeriodosMeiTac;
        ColOrigemOuSituacao = c.IncluirOrigemOuSituacao;
        ColObservacao = c.IncluirObservacao;
        ColDataAtualizacao = c.IncluirDataAtualizacao;
    }

    private ExportacaoColunasConfig MontarColunasConfig() => new()
    {
        IncluirCnpjCompleto = ColCnpjCompleto == true,
        IncluirCnpjBasico = ColCnpjBasico == true,
        IncluirRazaoSocial = ColRazaoSocial == true,
        IncluirSituacaoSimples = ColSituacaoSimples == true,
        IncluirSituacaoSimei = ColSituacaoSimei == true,
        IncluirResumoIbsCbs = ColResumoIbsCbs == true,
        IncluirSituacaoIbs = ColSituacaoIbs == true,
        IncluirSituacaoCbs = ColSituacaoCbs == true,
        IncluirPeriodosAnterioresSimples = ColPeriodosAnterioresSimples == true,
        IncluirPeriodosAnterioresSimei = ColPeriodosAnterioresSimei == true,
        IncluirPeriodosAnterioresIbsCbs = ColPeriodosAnterioresIbsCbs == true,
        IncluirEventosFuturosSimples = ColEventosFuturosSimples == true,
        IncluirEventosFuturosSimei = ColEventosFuturosSimei == true,
        IncluirEventosFuturosIbsCbs = ColEventosFuturosIbsCbs == true,
        IncluirPeriodosMeiTac = ColPeriodosMeiTac == true,
        IncluirOrigemOuSituacao = ColOrigemOuSituacao == true,
        IncluirObservacao = ColObservacao == true,
        IncluirDataAtualizacao = ColDataAtualizacao == true
    };

    [RelayCommand]
    private void DefinirValidade30() => DiasValidadeCache = 30;

    [RelayCommand]
    private void DefinirValidade60() => DiasValidadeCache = 60;

    [RelayCommand]
    private void DefinirValidade90() => DiasValidadeCache = 90;

    [RelayCommand]
    private void DefinirValidade180() => DiasValidadeCache = 180;

    [RelayCommand]
    private void AplicarColunasEssenciais()
    {
        CarregarColunas(ExportacaoColunasConfig.CriarPadraoEssencial());
        MensagemFeedback = "Modelo 'Essencial' selecionado. Clique em 'Salvar Configurações' para aplicar.";
    }

    [RelayCommand]
    private void AplicarColunasCompletas()
    {
        CarregarColunas(ExportacaoColunasConfig.CriarCompleto());
        MensagemFeedback = "Todas as colunas selecionadas. Clique em 'Salvar Configurações' para aplicar.";
    }

    public async Task CarregarStatusBaseLocalAsync()
    {
        try
        {
            RegistroBaseReceitaLocal? local = await AppServices.BaseReceitaUpdater.ObterBaseLocalAsync();
            string caminhoEfetivo = !string.IsNullOrWhiteSpace(CaminhoBaseSimples)
                ? CaminhoBaseSimples
                : local?.CaminhoArquivo ?? string.Empty;

            EstadoBaseSelecionada estado = EstadoBaseSelecionada.Avaliar(
                caminhoEfetivo,
                local,
                PastaCompartilhadaEquipe);

            if (!estado.Disponivel && local is null)
            {
                CompetenciaBaseLocal = "Não identificada";
                UltimaAtualizacaoBaseTexto = "Nunca atualizada";
                StatusBaseTexto = "Sem base local";
                ServidorAtivoTexto = "—";
                return;
            }

            CompetenciaBaseLocal = estado.CompetenciaExibicao;
            UltimaAtualizacaoBaseTexto = estado.AtualizadoEmUtc.HasValue
                ? $"{estado.AtualizadoEmUtc.Value.ToLocalTime():dd/MM/yyyy HH:mm}"
                : "—";
            ServidorAtivoTexto = estado.Fonte.HasValue
                ? BaseReceitaUpdaterService.FormatarNomeFonte(estado.Fonte.Value)
                : estado.EhBaseCompartilhada ? "Pasta da equipe" : "Arquivo local";
            StatusBaseTexto = estado.Disponivel
                ? (estado.EhBaseCompartilhada ? "Compartilhada" : "Disponível")
                : "Arquivo ausente — baixe novamente";

            if (estado.Disponivel && string.IsNullOrWhiteSpace(CaminhoBaseSimples) && !string.IsNullOrWhiteSpace(estado.CaminhoArquivo))
            {
                CaminhoBaseSimples = estado.CaminhoArquivo;
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao ler metadados locais da base mensal.", ex);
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
            string caminhoParaUsar = reg.CaminhoArquivo;

            // Se houver pasta da equipe configurada, publica a base mensal atualizada para toda a equipe.
            if (!string.IsNullOrWhiteSpace(PastaCompartilhadaEquipe) && Directory.Exists(PastaCompartilhadaEquipe))
            {
                string? caminhoCompartilhado = await AppServices.TeamSync.PublicarBaseMensalCompartilhadaAsync(
                    PastaCompartilhadaEquipe,
                    reg.CaminhoArquivo,
                    reg.Competencia,
                    _downloadBaseCts.Token);

                if (!string.IsNullOrWhiteSpace(caminhoCompartilhado))
                {
                    caminhoParaUsar = caminhoCompartilhado;
                }
            }

            CompetenciaBaseLocal = ArquivoBaseMensal.FormatarCompetenciaExibicao(reg.Competencia);
            UltimaAtualizacaoBaseTexto = $"{reg.BaixadoEmUtc.ToLocalTime():dd/MM/yyyy HH:mm} ({BaseReceitaUpdaterService.FormatarNomeFonte(reg.Fonte)})";
            ServidorAtivoTexto = BaseReceitaUpdaterService.FormatarNomeFonte(reg.Fonte);
            StatusBaseTexto = "Atualizada";
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 100;
            DetalhesDownloadTexto = resultado.Mensagem;
            ForcarNovaAtualizacao = false;

            CaminhoBaseSimples = caminhoParaUsar;
            AppUserSettings atual = AppServices.Settings.Atual;
            atual.CaminhoBaseSimples = caminhoParaUsar;
            AppServices.Settings.Salvar(atual);

            AppServices.Logger.Info(resultado.Mensagem);
        }
        catch (OperationCanceledException)
        {
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 0;
            StatusBaseTexto = "Cancelado";
            DetalhesDownloadTexto = "Download cancelado. Nenhum arquivo incompleto foi mantido.";
            AppServices.Logger.Info("Download da base Simples.zip cancelado pelo usuário.");
        }
        catch (Exception ex)
        {
            ProgressoBaseIndeterminado = false;
            ProgressoBasePercentual = 0;
            StatusBaseTexto = "Erro de conexão";
            PossuiErroBase = true;
            MensagemErroBase = $"Não foi possível concluir a atualização da base: {ex.Message}";
            DetalhesDownloadTexto = "Verifique a internet e tente novamente em instantes.";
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
    private async Task VerificarAtualizacaoAppAsync()
    {
        if (EmAtualizacaoApp)
        {
            return;
        }

        EmAtualizacaoApp = true;
        PossuiAtualizacaoAppDisponivel = false;
        _atualizacaoAppPendente = null;
        StatusAtualizacaoApp = "Verificando se há uma nova versão do Simnac...";

        try
        {
            ResultadoVerificacaoAppUpdate res = await AppServices.AppUpdater.VerificarAtualizacaoAsync(OrigemAtualizacaoApp);
            StatusAtualizacaoApp = res.Mensagem;
            PossuiAtualizacaoAppDisponivel = res.Disponivel;
            _atualizacaoAppPendente = res.Info;
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao verificar atualizações do aplicativo.", ex);
            StatusAtualizacaoApp = $"Não foi possível verificar atualizações agora: {ex.Message}";
        }
        finally
        {
            EmAtualizacaoApp = false;
        }
    }

    [RelayCommand]
    private async Task BaixarEAplicarAtualizacaoAppAsync()
    {
        if (EmAtualizacaoApp || _atualizacaoAppPendente is null)
        {
            return;
        }

        EmAtualizacaoApp = true;
        ProgressoAtualizacaoApp = 0;
        StatusAtualizacaoApp = "Baixando nova versão do Simnac...";

        try
        {
            var progresso = new Progress<int>(pct =>
            {
                ProgressoAtualizacaoApp = pct;
                StatusAtualizacaoApp = $"Baixando nova versão do Simnac ({pct}%)...";
            });

            await AppServices.AppUpdater.BaixarEAplicarAsync(
                _atualizacaoAppPendente,
                OrigemAtualizacaoApp,
                pct => ((IProgress<int>)progresso).Report(pct));
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao baixar/aplicar atualização do Simnac.", ex);
            StatusAtualizacaoApp = $"Falha ao atualizar o aplicativo: {ex.Message}";
            EmAtualizacaoApp = false;
        }
    }

    partial void OnEmCalibracaoPortalChanged(bool value)
    {
        OnPropertyChanged(nameof(PodeCalibrarPortal));
    }

    public async Task AtualizarCamposPortalAsync(Microsoft.UI.Xaml.Controls.WebView2 hiddenWebView)
    {
        if (EmCalibracaoPortal)
        {
            return;
        }

        EmCalibracaoPortal = true;
        StatusCalibracaoPortal = "Acessando o portal da Receita Federal em segundo plano para mapear os campos...";
        DetalhesSeletoresPortal = string.Empty;

        try
        {
            var calibrador = new PortalSelectorCalibratorService(AppServices.ScriptLoader);
            ResultadoCalibracaoPortal res = await calibrador.CalibrarSilenciosamenteAsync(hiddenWebView);
            StatusCalibracaoPortal = res.Mensagem;

            if (res.Sucesso)
            {
                DetalhesSeletoresPortal = $"Campo CNPJ: {res.SeletorCnpj}  |  Botão Consultar: {res.SeletorBotaoConsultar}  |  Painel: {res.SeletorPainelResultado}  |  Captcha: {res.TotalSeletoresCaptcha} seletores";
                AppServices.Logger.Info($"Calibração silenciosa do portal concluída: {DetalhesSeletoresPortal}");
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro na calibração silenciosa dos campos do portal.", ex);
            StatusCalibracaoPortal = $"Não foi possível recalibrar agora: {ex.Message}";
        }
        finally
        {
            EmCalibracaoPortal = false;
        }
    }

    [RelayCommand]
    private void RestaurarCamposPortalPadrao()
    {
        AppServices.ScriptLoader.RestaurarSeletoresPadrao();
        StatusCalibracaoPortal = "Mapeamento restaurado para o padrão original do Simnac.";
        DetalhesSeletoresPortal = string.Empty;
    }

    [RelayCommand]
    private async Task SelecionarPastaEquipeAsync()
    {
        try
        {
            string? pasta = await AppServices.FilePicker.SelecionarPastaAsync();
            if (string.IsNullOrWhiteSpace(pasta))
            {
                return;
            }

            PastaCompartilhadaEquipe = pasta;
            AppServices.AssociarPastaEquipe(pasta);
            AppUserSettings atual = AppServices.Settings.Atual;
            atual.ConfiguracaoInicialConcluida = true;
            AppServices.Settings.Salvar(atual);

            await SincronizarEquipeAgoraAsync();
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao selecionar pasta compartilhada da equipe.", ex);
            StatusSincronizacaoEquipe = $"Não foi possível abrir o seletor de pastas: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SincronizarEquipeAgoraAsync()
    {
        if (EmSincronizacaoEquipe)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(PastaCompartilhadaEquipe))
        {
            StatusSincronizacaoEquipe = "Selecione primeiro a pasta do SharePoint sincronizada pelo OneDrive.";
            return;
        }

        EmSincronizacaoEquipe = true;
        StatusSincronizacaoEquipe = "Sincronizando e consolidando consultas da equipe...";
        try
        {
            AppUserSettings atual = AppServices.Settings.Atual;
            atual.PastaCompartilhadaEquipe = PastaCompartilhadaEquipe.Trim();
            AppServices.Settings.Salvar(atual);

            var res = await AppServices.SincronizarEquipeSeConfiguradoAsync(forcarConsolidacao: true);
            StatusSincronizacaoEquipe = res is not null
                ? $"{res.Mensagem} ({DateTime.Now:HH:mm:ss})"
                : "Pasta compartilhada não encontrada neste computador.";

            if (!string.IsNullOrWhiteSpace(res?.CaminhoBaseMensalCompartilhada))
            {
                CaminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;
            }

            if (!string.IsNullOrWhiteSpace(res?.CaminhoAtualizacoesCompartilhado))
            {
                OrigemAtualizacaoApp = AppServices.Settings.Atual.OrigemAtualizacaoApp;
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao sincronizar pasta compartilhada manualmente.", ex);
            StatusSincronizacaoEquipe = $"Erro na sincronização: {ex.Message}";
        }
        finally
        {
            EmSincronizacaoEquipe = false;
        }
    }

    [RelayCommand]
    private async Task CriarEstruturaSharePointAsync()
    {
        string? pastaDestino = await AppServices.FilePicker.SelecionarPastaAsync();
        if (string.IsNullOrWhiteSpace(pastaDestino))
        {
            return;
        }

        string pastaPronta = Path.Combine(pastaDestino, "BaseSimnac");
        AppServices.TeamSync.InicializarEstruturaCompartilhada(pastaPronta);
        StatusSincronizacaoEquipe = $"Estrutura pronta criada em '{pastaPronta}'. Basta arrastar a pasta 'BaseSimnac' para o SharePoint!";
        AppServices.Logger.Info(StatusSincronizacaoEquipe);
    }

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
            TemaAplicacao = tema,
            OrigemAtualizacaoApp = string.IsNullOrWhiteSpace(OrigemAtualizacaoApp)
                ? AppUpdateService.UrlPadraoGitHub
                : OrigemAtualizacaoApp.Trim(),
            PastaCompartilhadaEquipe = PastaCompartilhadaEquipe.Trim(),
            ConfiguracaoInicialConcluida = true,
            ColunasExportacao = MontarColunasConfig()
        };

        AppServices.Settings.Salvar(novo);
        AppServices.AplicarTemaCallback?.Invoke(AppServices.ConverterTema(tema));
        MensagemFeedback = "Configurações e colunas do relatório salvas com sucesso!";
    }

    private void CopiarParaAreaTransferencia(string texto)
    {
        var package = new DataPackage();
        package.SetText(texto);
        Clipboard.SetContent(package);
        MensagemFeedback = $"Caminho copiado: {texto}";
    }
}
