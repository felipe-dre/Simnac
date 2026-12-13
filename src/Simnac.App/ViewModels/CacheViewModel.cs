using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.ViewModels;

public sealed record CacheDisplayItem(
    string CnpjCompleto,
    string RazaoSocial,
    string StatusSimples,
    string StatusIbsCbs,
    string Origem,
    string UltimaVerificacao,
    string ValidadeTexto);

/// <summary>
/// ViewModel da tela "Empresas Consultadas":
/// busca por CNPJ/Razão Social, filtros contábeis claros e exportação para Excel da seleção filtrada ou da base completa.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public partial class CacheViewModel : ObservableObject
{
    private List<RegistroCacheEmpresa> _ultimosFiltrados = new();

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
                    ValidadeTexto: validade));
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
            $"Simnac_Empresas_Filtradas_{DateTime.Now:yyyyMMdd}",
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
            $"Simnac_Base_Completa_{DateTime.Now:yyyyMMdd}",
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
