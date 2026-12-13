using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;

namespace Simnac.App.ViewModels;

public sealed record LoteOptionItem(long Id, string Descricao)
{
    public override string ToString() => Descricao;
}

public sealed record FilaLiveItem(
    string CnpjCompleto,
    string RazaoSocial,
    string StatusResumo);

/// <summary>
/// ViewModel da tela do Motor WebView2 em Modo Copiloto:
/// gerencia o lote selecionado, progresso da fila, painel Fila ao Vivo, alertas de hCaptcha e exportação CSV/Excel.
/// </summary>
public partial class MotorWebViewViewModel : ObservableObject
{
    [ObservableProperty]
    private int _indiceLoteSelecionado = -1;

    [ObservableProperty]
    private bool _emExecucao;

    [ObservableProperty]
    private bool _aguardandoCaptcha;

    [ObservableProperty]
    private string _cnpjAtual = "—";

    [ObservableProperty]
    private string _statusMotor = "Selecione um lote para iniciar a fila de consulta no portal da Receita Federal.";

    [ObservableProperty]
    private double _progressoPercentual;

    [ObservableProperty]
    private string _contadorFila = "0 / 0";

    [ObservableProperty]
    private string _resumoPendentes = "0 pendentes";

    public string ResumoCadencia =>
        $"Cadência: {AppServices.Settings.Atual.PausaMinimaSegundos}–{AppServices.Settings.Atual.PausaMaximaSegundos}s (jitter)";

    public ObservableCollection<LoteOptionItem> LotesDisponiveis { get; } = new();
    public ObservableCollection<FilaLiveItem> ItensFilaAoVivo { get; } = new();

    public long? ObterLoteSelecionadoId()
    {
        if (IndiceLoteSelecionado >= 0 && IndiceLoteSelecionado < LotesDisponiveis.Count)
        {
            return LotesDisponiveis[IndiceLoteSelecionado].Id;
        }

        return null;
    }

    [RelayCommand]
    public async Task CarregarLotesAsync()
    {
        await AppServices.CacheRepository.InicializarAsync();
        IReadOnlyList<LoteProcessamento> lotes = await AppServices.CacheRepository.ListarLotesRecentesAsync(25);

        LotesDisponiveis.Clear();
        foreach (LoteProcessamento lote in lotes)
        {
            LotesDisponiveis.Add(new LoteOptionItem(
                lote.Id,
                $"Lote #{lote.Id} — {lote.NomeArquivoOrigem} ({lote.TotalEnfileiradosWeb} pendentes web)"));
        }

        if (LotesDisponiveis.Count > 0 && IndiceLoteSelecionado < 0)
        {
            IndiceLoteSelecionado = 0;
        }

        await CarregarFilaAoVivoAsync();
    }

    public async Task CarregarFilaAoVivoAsync()
    {
        long? loteId = ObterLoteSelecionadoId();
        ItensFilaAoVivo.Clear();
        if (!loteId.HasValue)
        {
            ResumoPendentes = "0 pendentes";
            return;
        }

        IReadOnlyList<ItemFilaConsulta> itens = await AppServices.CacheRepository.ListarItensFilaPorLoteAsync(loteId.Value);
        int pendentes = itens.Count(i => i.StatusFila is StatusItemFila.Pendente or StatusItemFila.EmConsulta or StatusItemFila.AguardandoCaptcha);
        ResumoPendentes = $"{pendentes:N0} pendentes";

        foreach (ItemFilaConsulta item in itens.Where(i => i.StatusFila != StatusItemFila.DescartadoNaTriagem && i.StatusFila != StatusItemFila.IgnoradoPeloCache).Take(100))
        {
            string resumo = item.StatusFila switch
            {
                StatusItemFila.Concluido when item.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular => "IBS/CBS Regular",
                StatusItemFila.Concluido => item.StatusSimples.ToString(),
                StatusItemFila.AguardandoCaptcha => "Aguardando Captcha",
                StatusItemFila.EmConsulta => "Consultando...",
                StatusItemFila.Erro => "Erro",
                _ => "Na Fila"
            };

            ItensFilaAoVivo.Add(new FilaLiveItem(
                item.CnpjCompleto,
                string.IsNullOrWhiteSpace(item.RazaoSocial) ? "Razão social pendente" : item.RazaoSocial,
                resumo));
        }
    }

    public void AtualizarProgresso(int processados, int total, string cnpjAtual, string status, bool captchaAtivo)
    {
        CnpjAtual = cnpjAtual;
        StatusMotor = status;
        AguardandoCaptcha = captchaAtivo;
        ContadorFila = $"{processados} / {total}";
        ProgressoPercentual = total > 0 ? Math.Round((double)processados * 100.0 / total, 1) : 0;
    }

    [RelayCommand]
    private async Task ExportarCsvAsync()
    {
        long? loteId = ObterLoteSelecionadoId();
        if (!loteId.HasValue)
        {
            StatusMotor = "Selecione um lote antes de exportar.";
            return;
        }

        string? destino = await AppServices.FilePicker.SelecionarDestinoExportacaoAsync(
            $"Simnac_Lote_{loteId.Value}",
            "Arquivo CSV (UTF-8)",
            ".csv");

        if (string.IsNullOrWhiteSpace(destino))
        {
            return;
        }

        IReadOnlyList<ItemFilaConsulta> itens = await AppServices.CacheRepository.ListarItensFilaPorLoteAsync(loteId.Value);
        await AppServices.Exportador.ExportarCsvAsync(destino, itens);
        StatusMotor = $"Exportação CSV concluída ({itens.Count:N0} registros) em {Path.GetFileName(destino)}.";
        AppServices.Logger.Info(StatusMotor);
    }

    [RelayCommand]
    private async Task ExportarExcelAsync()
    {
        long? loteId = ObterLoteSelecionadoId();
        if (!loteId.HasValue)
        {
            StatusMotor = "Selecione um lote antes de exportar.";
            return;
        }

        string? destino = await AppServices.FilePicker.SelecionarDestinoExportacaoAsync(
            $"Simnac_Lote_{loteId.Value}",
            "Planilha Excel (.xlsx)",
            ".xlsx");

        if (string.IsNullOrWhiteSpace(destino))
        {
            return;
        }

        IReadOnlyList<ItemFilaConsulta> itens = await AppServices.CacheRepository.ListarItensFilaPorLoteAsync(loteId.Value);
        await AppServices.Exportador.ExportarExcelAsync(destino, itens);
        StatusMotor = $"Exportação Excel concluída ({itens.Count:N0} registros) em {Path.GetFileName(destino)}.";
        AppServices.Logger.Info(StatusMotor);
    }
}
