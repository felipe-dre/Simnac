using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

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
/// ViewModel da etapa "2. Consultar na Receita":
/// executa a fila de consultas pendentes no portal oficial, exibe progresso amigável
/// e permite exportar a planilha (Excel ou CSV) a qualquer momento, mesmo pausando.
/// Autor: Felipe S — 2026-12-13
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
    private string _statusMotor = "Selecione um lote analisado e clique em 'Iniciar Consultas'.";

    [ObservableProperty]
    private double _progressoPercentual;

    [ObservableProperty]
    private string _contadorFila = "0 / 0";

    [ObservableProperty]
    private string _resumoPendentes = "0 pendentes";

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
                $"Lote #{lote.Id} — {lote.NomeArquivoOrigem} ({lote.TotalEnfileiradosWeb:N0} para consultar)"));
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
        ResumoPendentes = $"{pendentes:N0} pendente(s)";

        foreach (ItemFilaConsulta item in itens.Where(i => i.StatusFila != StatusItemFila.DescartadoNaTriagem && i.StatusFila != StatusItemFila.IgnoradoPeloCache).Take(120))
        {
            string resumo = item.StatusFila switch
            {
                StatusItemFila.Concluido when item.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular => "IBS/CBS Regular",
                StatusItemFila.Concluido => ExportadorResultadosService.TraduzirSimples(item.StatusSimples),
                StatusItemFila.AguardandoCaptcha => "Verificação na tela",
                StatusItemFila.EmConsulta => "Consultando...",
                StatusItemFila.Erro => "Erro",
                _ => "Na fila"
            };

            ItensFilaAoVivo.Add(new FilaLiveItem(
                item.CnpjCompleto,
                string.IsNullOrWhiteSpace(item.RazaoSocial) ? "Razão social será preenchida na consulta" : item.RazaoSocial,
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
        await AppServices.Exportador.ExportarCsvAsync(destino, itens, colunas: AppServices.Settings.Atual.ColunasExportacao);
        StatusMotor = $"Arquivo CSV salvo com sucesso ({itens.Count:N0} empresas) em {Path.GetFileName(destino)}.";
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
        await AppServices.Exportador.ExportarExcelAsync(destino, itens, colunas: AppServices.Settings.Atual.ColunasExportacao);
        StatusMotor = $"Planilha Excel salva com sucesso ({itens.Count:N0} empresas) em {Path.GetFileName(destino)}.";
        AppServices.Logger.Info(StatusMotor);
    }
}
