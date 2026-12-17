using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.ViewModels;

/// <summary>
/// Larguras dinâmicas das colunas da tabela "Empresas Consultadas" (redimensionáveis estilo Excel).
/// </summary>
public partial class LargurasColunasCache : ObservableObject
{
    [ObservableProperty] private double _cnpj = 150;
    [ObservableProperty] private double _razao = 290;
    [ObservableProperty] private double _simples = 200;
    [ObservableProperty] private double _ibsCbs = 200;
    [ObservableProperty] private double _origem = 140;
    [ObservableProperty] private double _data = 140;
    [ObservableProperty] private double _validade = 110;

    public void Ajustar(string coluna, double delta)
    {
        switch (coluna)
        {
            case "cnpj":
                Cnpj = Math.Clamp(Cnpj + delta, 90, 320);
                break;

            case "razao":
                Razao = Math.Clamp(Razao + delta, 120, 680);
                break;

            case "simples":
                Simples = Math.Clamp(Simples + delta, 110, 420);
                break;

            case "ibscbs":
                IbsCbs = Math.Clamp(IbsCbs + delta, 110, 420);
                break;

            case "origem":
                Origem = Math.Clamp(Origem + delta, 90, 280);
                break;

            case "data":
                Data = Math.Clamp(Data + delta, 100, 260);
                break;

            case "validade":
                Validade = Math.Clamp(Validade + delta, 80, 220);
                break;
        }
    }
}

public sealed record CacheDisplayItem(
    string CnpjCompleto,
    string RazaoSocial,
    string StatusSimples,
    string StatusIbsCbs,
    string Origem,
    string UltimaVerificacao,
    string ValidadeTexto,
    LargurasColunasCache Colunas);

/// <summary>
/// ViewModel da tela "Empresas Consultadas":
/// busca em tempo real por CNPJ/Razão Social, filtros contábeis automáticos, colunas redimensionáveis
/// e exportação para Excel com nome padrão Simnac_Dataehora.
/// Autor: Felipe S — 2026-12-16
/// </summary>
public partial class CacheViewModel : ObservableObject
{
    private List<RegistroCacheEmpresa> _ultimosFiltrados = new();

    public LargurasColunasCache Colunas { get; } = new();

    [ObservableProperty]
    private string _filtroBusca = string.Empty;

    [ObservableProperty]
    private int _indiceFiltroChip;

    [ObservableProperty]
    private string _resumoCache = "Carregando empresas consultadas...";

    [ObservableProperty]
    private string _mensagemExportacao = string.Empty;

    public ObservableCollection<CacheDisplayItem> Registros { get; } = new();

    [RelayCommand]
    public async Task CarregarAsync()
    {
        try
        {
            await AppServices.CacheRepository.InicializarAsync();
            // Busca até 50.000 registros para permitir filtros e exportação precisa sem perder itens.
            IReadOnlyList<RegistroCacheEmpresa> lista =
                await AppServices.CacheRepository.ListarCacheAsync(FiltroBusca, limite: 50000);

            int diasValidade = AppServices.Settings.Atual.DiasValidadeCache;
            DateTimeOffset agora = DateTimeOffset.UtcNow;

            _ultimosFiltrados = AplicarFiltro(lista, IndiceFiltroChip, agora, diasValidade).ToList();

            Registros.Clear();
            foreach (RegistroCacheEmpresa reg in _ultimosFiltrados.Take(500))
            {
                int diasRestantes = (int)Math.Ceiling((reg.UltimaVerificacaoUtc.AddDays(diasValidade) - agora).TotalDays);
                string validade = diasRestantes >= 0 ? $"Válida ({diasRestantes}d)" : "Revisar";

                Registros.Add(new CacheDisplayItem(
                    CnpjCompleto: reg.CnpjCompleto,
                    RazaoSocial: string.IsNullOrWhiteSpace(reg.RazaoSocial) ? "—" : reg.RazaoSocial,
                    StatusSimples: ExportadorResultadosService.TraduzirSimples(reg.StatusSimples),
                    StatusIbsCbs: ExportadorResultadosService.TraduzirIbsCbs(reg.StatusIbsCbs),
                    Origem: reg.Origem == OrigemResultado.PortalReceitaWebView ? "Portal da Receita" : "Base Mensal",
                    UltimaVerificacao: reg.UltimaVerificacaoUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    ValidadeTexto: validade,
                    Colunas: Colunas));
            }

            int totalGeral = await AppServices.CacheRepository.ContarTotalCacheAsync();
            string complementoLimite = _ultimosFiltrados.Count > 500
                ? $" (mostrando as 500 mais recentes na tabela; a exportação inclui todas as {_ultimosFiltrados.Count:N0} filtradas)"
                : string.Empty;

            ResumoCache = $"{_ultimosFiltrados.Count:N0} empresa(s) encontrada(s) de {totalGeral:N0} na base{complementoLimite}.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao carregar empresas consultadas.", ex);
            ResumoCache = $"Erro ao carregar base de empresas: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportarFiltradasExcelAsync()
    {
        if (_ultimosFiltrados.Count == 0)
        {
            MensagemExportacao = "Não há empresas no filtro atual para exportar.";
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

        await AppServices.Exportador.ExportarBaseExcelAsync(
            destino,
            _ultimosFiltrados,
            colunas: AppServices.Settings.Atual.ColunasExportacao);

        MensagemExportacao = $"Planilha filtrada salva com {_ultimosFiltrados.Count:N0} empresa(s) em {Path.GetFileName(destino)}.";
        AppServices.Logger.Info(MensagemExportacao);
    }

    [RelayCommand]
    private async Task ExportarBaseCompletaExcelAsync()
    {
        await AppServices.CacheRepository.InicializarAsync();
        IReadOnlyList<RegistroCacheEmpresa> todaBase =
            await AppServices.CacheRepository.ListarCacheAsync(null, limite: 500000);

        if (todaBase.Count == 0)
        {
            MensagemExportacao = "A base ainda não possui empresas consultadas para exportar.";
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

        await AppServices.Exportador.ExportarBaseExcelAsync(
            destino,
            todaBase,
            colunas: AppServices.Settings.Atual.ColunasExportacao);

        MensagemExportacao = $"Base completa salva com {todaBase.Count:N0} empresa(s) em {Path.GetFileName(destino)}.";
        AppServices.Logger.Info(MensagemExportacao);
    }

    private static IEnumerable<RegistroCacheEmpresa> AplicarFiltro(
        IEnumerable<RegistroCacheEmpresa> origem,
        int indiceFiltro,
        DateTimeOffset agora,
        int diasValidade)
    {
        return indiceFiltro switch
        {
            1 => origem.Where(r => r.StatusSimples == StatusSimplesNacional.OptanteSimples && r.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular),
            2 => origem.Where(r => r.StatusSimples == StatusSimplesNacional.OptanteSimples && r.StatusIbsCbs != StatusRegimeIbsCbs.RegimeRegular),
            3 => origem.Where(r => r.StatusSimples == StatusSimplesNacional.NaoOptante),
            4 => origem.Where(r => r.StatusSimples == StatusSimplesNacional.Mei),
            5 => origem.Where(r => !r.EstaValido(agora, diasValidade)),
            _ => origem
        };
    }
}
