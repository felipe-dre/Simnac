using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da Camada 1 + Camada 2: seleção de lote e Simples.zip/Parquet,
/// presets de validade (30/60/90d), execução da triagem DuckDB + SQLite e 6 cards de resumo.
/// </summary>
public partial class TriagemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _caminhoArquivoLote = string.Empty;

    [ObservableProperty]
    private string _caminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;

    [ObservableProperty]
    private string _resumoBaseLocal = "Nenhuma base gerenciada baixada (baixe em Configurações)";

    [ObservableProperty]
    private double _diasValidadeCache = AppServices.Settings.Atual.DiasValidadeCache;

    [ObservableProperty]
    private bool _consultarNaoEncontrados = AppServices.Settings.Atual.ConsultarNaoEncontradosNaBaseOffline;

    [ObservableProperty]
    private bool _estaProcessando;

    [ObservableProperty]
    private bool _possuiResultado;

    [ObservableProperty]
    private string _mensagemProgresso = "Selecione um arquivo de lote (CSV, TXT ou XLSX) para iniciar a triagem.";

    [ObservableProperty]
    private string _tempoExecucaoTexto = "Execute a triagem para ver o resultado";

    [ObservableProperty]
    private string _resumoValidos = "—";

    [ObservableProperty]
    private string _resumoDuplicados = "—";

    [ObservableProperty]
    private string _resumoInvalidos = "—";

    [ObservableProperty]
    private string _resumoDescartadosOffline = "—";

    [ObservableProperty]
    private string _resumoCache = "—";

    [ObservableProperty]
    private string _resumoFilaWeb = "—";

    [RelayCommand]
    private void DefinirValidade30() => DiasValidadeCache = 30;

    [RelayCommand]
    private void DefinirValidade60() => DiasValidadeCache = 60;

    [RelayCommand]
    private void DefinirValidade90() => DiasValidadeCache = 90;

    [RelayCommand]
    private void IrParaMotorWebView() => AppServices.NavegarParaCallback?.Invoke("motor");

    [RelayCommand]
    private void IrParaConfiguracoes() => AppServices.NavegarParaCallback?.Invoke("configuracoes");

    public async Task CarregarEstadoBaseLocalAsync()
    {
        if (!string.IsNullOrWhiteSpace(AppServices.Settings.Atual.CaminhoBaseSimples))
        {
            CaminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;
        }

        try
        {
            RegistroBaseReceitaLocal? local = await AppServices.BaseReceitaUpdater.ObterBaseLocalAsync();
            if (local is not null && File.Exists(local.CaminhoArquivo))
            {
                ResumoBaseLocal = $"Base gerenciada ativa: competência {local.Competencia} ({BaseReceitaUpdaterService.FormatarNomeFonte(local.Fonte)})";
                if (string.IsNullOrWhiteSpace(CaminhoBaseSimples))
                {
                    CaminhoBaseSimples = local.CaminhoArquivo;
                }
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao carregar status da base local na tela de Triagem.", ex);
        }
    }

    [RelayCommand]
    private async Task SelecionarLoteAsync()
    {
        string? caminho = await AppServices.FilePicker.SelecionarArquivoEntradaAsync(
            new[] { ".csv", ".txt", ".xlsx" });

        if (!string.IsNullOrWhiteSpace(caminho))
        {
            CaminhoArquivoLote = caminho;
        }
    }

    [RelayCommand]
    private async Task SelecionarBaseSimplesAsync()
    {
        string? caminho = await AppServices.FilePicker.SelecionarArquivoEntradaAsync(
            new[] { ".zip", ".parquet", ".csv" });

        if (!string.IsNullOrWhiteSpace(caminho))
        {
            CaminhoBaseSimples = caminho;
            AppUserSettings atual = AppServices.Settings.Atual;
            atual.CaminhoBaseSimples = caminho;
            AppServices.Settings.Salvar(atual);
        }
    }

    [RelayCommand]
    private async Task ExecutarTriagemAsync()
    {
        if (EstaProcessando)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CaminhoArquivoLote) || !File.Exists(CaminhoArquivoLote))
        {
            MensagemProgresso = "Selecione um arquivo de lote válido antes de iniciar a triagem.";
            return;
        }

        EstaProcessando = true;
        PossuiResultado = false;
        try
        {
            var progresso = new Progress<string>(msg => MensagemProgresso = msg);
            var settings = new ConsultaQueueSettings
            {
                DiasValidadeCache = Math.Clamp((int)Math.Round(DiasValidadeCache), 1, 365),
                ConsultarNaoEncontradosNaBaseOffline = ConsultarNaoEncontrados,
                PausaMinimaSegundos = AppServices.Settings.Atual.PausaMinimaSegundos,
                PausaMaximaSegundos = AppServices.Settings.Atual.PausaMaximaSegundos
            };

            ResumoTriagemLote resumo = await AppServices.Orquestrador.ExecutarTriagemAsync(
                CaminhoArquivoLote,
                string.IsNullOrWhiteSpace(CaminhoBaseSimples) ? null : CaminhoBaseSimples,
                settings,
                progresso);

            ResumoValidos = resumo.Lote.TotalImportados.ToString("N0");
            ResumoDuplicados = resumo.Importacao.DuplicadosRemovidos.ToString("N0");
            ResumoInvalidos = resumo.Importacao.LinhasInvalidas.Count.ToString("N0");
            ResumoDescartadosOffline = resumo.DescartadosNaoOptantesOuMei.ToString("N0");
            ResumoCache = resumo.ReaproveitadosDoCache.ToString("N0");
            ResumoFilaWeb = resumo.PendentesParaWebView.ToString("N0");
            TempoExecucaoTexto = $"Lote #{resumo.Lote.Id} concluído em {resumo.TempoTriagemOffline.TotalSeconds:F1}s";
            PossuiResultado = true;

            AppServices.Logger.Info($"Triagem concluída: {TempoExecucaoTexto} | Fila WebView2: {ResumoFilaWeb}");
            MensagemProgresso = "Triagem concluída! Clique em 'Ir para Motor WebView2' para iniciar as consultas.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao executar triagem offline.", ex);
            MensagemProgresso = $"Falha na triagem: {ex.Message}";
        }
        finally
        {
            EstaProcessando = false;
        }
    }
}
