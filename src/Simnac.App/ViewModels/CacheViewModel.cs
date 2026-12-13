using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;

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
/// ViewModel da tela de consulta ao Cache Local SQLite com filtros rápidos por enquadramento e validade.
/// </summary>
public partial class CacheViewModel : ObservableObject
{
    [ObservableProperty]
    private string _filtroBusca = string.Empty;

    [ObservableProperty]
    private int _indiceFiltroChip;

    [ObservableProperty]
    private string _resumoCache = "Carregando registros...";

    public ObservableCollection<CacheDisplayItem> Registros { get; } = new();

    [RelayCommand]
    public async Task CarregarAsync()
    {
        try
        {
            await AppServices.CacheRepository.InicializarAsync();
            IReadOnlyList<RegistroCacheEmpresa> lista =
                await AppServices.CacheRepository.ListarCacheAsync(FiltroBusca, limite: 500);

            int diasValidade = AppServices.Settings.Atual.DiasValidadeCache;
            DateTimeOffset agora = DateTimeOffset.UtcNow;

            IEnumerable<RegistroCacheEmpresa> filtrados = IndiceFiltroChip switch
            {
                1 => lista.Where(r => r.StatusSimples == StatusSimplesNacional.OptanteSimples && r.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular),
                2 => lista.Where(r => r.StatusSimples == StatusSimplesNacional.OptanteSimples && r.StatusIbsCbs != StatusRegimeIbsCbs.RegimeRegular),
                3 => lista.Where(r => r.StatusSimples == StatusSimplesNacional.NaoOptante),
                4 => lista.Where(r => r.StatusSimples == StatusSimplesNacional.Mei),
                5 => lista.Where(r => !r.EstaValido(agora, diasValidade)),
                _ => lista
            };

            Registros.Clear();
            foreach (RegistroCacheEmpresa reg in filtrados)
            {
                int diasRestantes = (int)Math.Ceiling((reg.UltimaVerificacaoUtc.AddDays(diasValidade) - agora).TotalDays);
                string validade = diasRestantes >= 0 ? $"Válido ({diasRestantes}d)" : "Expirado";

                Registros.Add(new CacheDisplayItem(
                    CnpjCompleto: reg.CnpjCompleto,
                    RazaoSocial: string.IsNullOrWhiteSpace(reg.RazaoSocial) ? "—" : reg.RazaoSocial,
                    StatusSimples: reg.StatusSimples.ToString(),
                    StatusIbsCbs: reg.StatusIbsCbs.ToString(),
                    Origem: reg.Origem == OrigemResultado.PortalReceitaWebView ? "Portal Receita" : "DuckDB Offline",
                    UltimaVerificacao: reg.UltimaVerificacaoUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    ValidadeTexto: validade));
            }

            int totalGeral = await AppServices.CacheRepository.ContarTotalCacheAsync();
            ResumoCache = $"Exibindo {Registros.Count:N0} de {totalGeral:N0} empresas armazenadas • validade padrão de {diasValidade} dias.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao listar cache local.", ex);
            ResumoCache = $"Erro ao ler cache: {ex.Message}";
        }
    }
}
