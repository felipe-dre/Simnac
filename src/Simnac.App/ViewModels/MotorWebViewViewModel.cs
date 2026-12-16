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

/// <summary>
/// Item observável da fila de empresas; permite atualizar status e razão social in-place
/// sem limpar a coleção nem resetar a barra de rolagem do usuário.
/// </summary>
public partial class FilaLiveItem : ObservableObject
{
    public string CnpjCompleto { get; }

    [ObservableProperty]
    private string _razaoSocial;

    [ObservableProperty]
    private string _statusResumo;

    public FilaLiveItem(string cnpjCompleto, string razaoSocial, string statusResumo)
    {
        CnpjCompleto = cnpjCompleto;
        _razaoSocial = razaoSocial;
        _statusResumo = statusResumo;
    }
}

/// <summary>
/// ViewModel da etapa "2. Consultar na Receita":
/// executa a fila de consultas pendentes com estimativa de tempo em tempo real,
/// atualização in-place da lista (preservando a rolagem e ordem topo-para-baixo) e exportação imediata.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public partial class MotorWebViewViewModel : ObservableObject
{
    private readonly Dictionary<string, FilaLiveItem> _mapaFilaPorCnpj = new(StringComparer.Ordinal);
    private int _pendentesAtuais;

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
    private string _estimativaTempoTexto = "Tempo estimado: —";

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

    /// <summary>
    /// Carrega a lista de empresas do lote selecionado ordenada do topo para baixo:
    /// pendentes/em consulta primeiro (exata ordem de execução) seguidos dos já concluídos.
    /// Chamado apenas ao trocar de lote ou ao finalizar/pausar, para não atrapalhar a rolagem durante a execução.
    /// </summary>
    public async Task CarregarFilaAoVivoAsync()
    {
        long? loteId = ObterLoteSelecionadoId();
        ItensFilaAoVivo.Clear();
        _mapaFilaPorCnpj.Clear();

        if (!loteId.HasValue)
        {
            _pendentesAtuais = 0;
            ResumoPendentes = "0 pendentes";
            EstimativaTempoTexto = "Tempo estimado: —";
            return;
        }

        IReadOnlyList<ItemFilaConsulta> itens = await AppServices.CacheRepository.ListarItensFilaPorLoteAsync(loteId.Value);

        List<ItemFilaConsulta> relevantes = itens
            .Where(i => i.StatusFila != StatusItemFila.DescartadoNaTriagem && i.StatusFila != StatusItemFila.IgnoradoPeloCache)
            .ToList();

        // Ordena do topo para baixo: quem será consultado agora e em seguida fica sempre no topo (Id ASC).
        List<ItemFilaConsulta> ordenados = relevantes
            .OrderBy(i => i.StatusFila is StatusItemFila.EmConsulta or StatusItemFila.AguardandoCaptcha or StatusItemFila.Pendente ? 0 : 1)
            .ThenBy(i => i.Id)
            .ToList();

        _pendentesAtuais = relevantes.Count(i => i.StatusFila is StatusItemFila.Pendente or StatusItemFila.EmConsulta or StatusItemFila.AguardandoCaptcha);
        ResumoPendentes = $"{_pendentesAtuais:N0} pendente(s)";
        AtualizarEstimativaInicial(_pendentesAtuais);

        foreach (ItemFilaConsulta item in ordenados)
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

            var visual = new FilaLiveItem(
                item.CnpjCompleto,
                string.IsNullOrWhiteSpace(item.RazaoSocial) ? "Razão social será preenchida na consulta" : item.RazaoSocial,
                resumo);

            ItensFilaAoVivo.Add(visual);
            _mapaFilaPorCnpj[item.CnpjCompleto] = visual;
        }
    }

    /// <summary>
    /// Atualiza progresso, ETA e status do CNPJ atual in-place (sem limpar a lista nem mexer na rolagem).
    /// </summary>
    public void AtualizarProgresso(ProgressoMotorWebView p)
    {
        CnpjAtual = p.CnpjAtual;
        StatusMotor = p.Mensagem;
        AguardandoCaptcha = p.AguardandoCaptcha;
        ContadorFila = $"{p.Processados:N0} / {p.Total:N0}";
        ProgressoPercentual = p.Total > 0 ? Math.Round((double)p.Processados * 100.0 / p.Total, 1) : 0;

        int restantes = Math.Max(0, p.Total - p.Processados);
        ResumoPendentes = $"{restantes:N0} pendente(s)";

        if (p.TempoRestanteEstimado.HasValue)
        {
            EstimativaTempoTexto = restantes == 0
                ? "Concluído!"
                : $"Tempo restante estimado: ~{FormatarEstimativa(p.TempoRestanteEstimado.Value)}";
        }

        // Atualiza apenas o item correspondente in-place: a barra de rolagem do ListView permanece exatamente onde o usuário deixou.
        if (!string.IsNullOrWhiteSpace(p.CnpjAtual) && _mapaFilaPorCnpj.TryGetValue(p.CnpjAtual, out FilaLiveItem? itemVisual))
        {
            if (!string.IsNullOrWhiteSpace(p.StatusItemAtual))
            {
                itemVisual.StatusResumo = p.StatusItemAtual;
            }

            if (!string.IsNullOrWhiteSpace(p.RazaoSocialAtual))
            {
                itemVisual.RazaoSocial = p.RazaoSocialAtual;
            }
        }
    }

    private void AtualizarEstimativaInicial(int pendentes)
    {
        if (pendentes <= 0)
        {
            EstimativaTempoTexto = "Nenhuma consulta pendente neste lote";
            return;
        }

        AppUserSettings cfg = AppServices.Settings.Atual;
        double mediaSegundosPorCnpj = 4.0 + ((Math.Max(1, cfg.PausaMinimaSegundos) + Math.Max(cfg.PausaMinimaSegundos, cfg.PausaMaximaSegundos)) / 2.0);
        TimeSpan estimativa = TimeSpan.FromSeconds(pendentes * mediaSegundosPorCnpj);
        EstimativaTempoTexto = $"Tempo estimado: ~{FormatarEstimativa(estimativa)} ({pendentes:N0} empresa(s))";
    }

    private static string FormatarEstimativa(TimeSpan tempo)
    {
        if (tempo.TotalHours >= 1)
            return $"{(int)tempo.TotalHours}h {tempo.Minutes:D2}min";
        if (tempo.TotalMinutes >= 1)
            return $"{tempo.Minutes} min {tempo.Seconds:D2}s";
        return $"{Math.Max(1, (int)Math.Round(tempo.TotalSeconds))}s";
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
            $"Simnac_{DateTime.Now:yyyyMMdd_HHmmss}",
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
            $"Simnac_{DateTime.Now:yyyyMMdd_HHmmss}",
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
