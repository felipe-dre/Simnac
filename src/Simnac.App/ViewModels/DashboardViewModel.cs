using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;

namespace Simnac.App.ViewModels;

public sealed record LoteResumoItem(
    long Id,
    string CodigoLote,
    string NomeArquivo,
    string DataFormatada,
    int TotalImportados,
    int DescartadosOffline,
    int AtendidosCache,
    int FilaWeb);

/// <summary>
/// ViewModel do Dashboard exibindo os 4 KPIs executivos, o funil em 3 camadas do último lote e o histórico recente.
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    [ObservableProperty]
    private int _totalEmpresasNoCache;

    [ObservableProperty]
    private string _economiaConsultasWeb = "0,0%";

    [ObservableProperty]
    private int _totalSimplesIbsCbsRegular;

    [ObservableProperty]
    private int _pendentesUltimoLote;

    [ObservableProperty]
    private string _nomeUltimoLote = "Nenhum lote processado";

    [ObservableProperty]
    private int _funilImportados;

    [ObservableProperty]
    private int _funilOffline;

    [ObservableProperty]
    private int _funilCache;

    [ObservableProperty]
    private int _funilWeb;

    [ObservableProperty]
    private double _funilOfflinePct;

    [ObservableProperty]
    private double _funilCachePct;

    [ObservableProperty]
    private double _funilWebPct;

    [ObservableProperty]
    private string _mensagemStatus = "Carregando indicadores locais...";

    public ObservableCollection<LoteResumoItem> LotesRecentes { get; } = new();

    [RelayCommand]
    public async Task CarregarAsync()
    {
        try
        {
            await AppServices.CacheRepository.InicializarAsync();
            TotalEmpresasNoCache = await AppServices.CacheRepository.ContarTotalCacheAsync();

            IReadOnlyList<RegistroCacheEmpresa> amostraCache = await AppServices.CacheRepository.ListarCacheAsync(null, limite: 5000);
            TotalSimplesIbsCbsRegular = amostraCache.Count(r =>
                r.StatusSimples == StatusSimplesNacional.OptanteSimples &&
                r.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular);

            IReadOnlyList<LoteProcessamento> lotes = await AppServices.CacheRepository.ListarLotesRecentesAsync(10);
            LotesRecentes.Clear();

            foreach (LoteProcessamento lote in lotes)
            {
                LotesRecentes.Add(new LoteResumoItem(
                    Id: lote.Id,
                    CodigoLote: $"#{lote.Id}",
                    NomeArquivo: lote.NomeArquivoOrigem,
                    DataFormatada: lote.CriadoEmUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    TotalImportados: lote.TotalImportados,
                    DescartadosOffline: lote.TotalDescartadosOffline,
                    AtendidosCache: lote.TotalAtendidosPeloCache,
                    FilaWeb: lote.TotalEnfileiradosWeb));
            }

            LoteProcessamento? ultimo = lotes.FirstOrDefault();
            if (ultimo is not null && ultimo.TotalImportados > 0)
            {
                NomeUltimoLote = $"Lote #{ultimo.Id} — {ultimo.NomeArquivoOrigem}";
                FunilImportados = ultimo.TotalImportados;
                FunilOffline = ultimo.TotalDescartadosOffline;
                FunilCache = ultimo.TotalAtendidosPeloCache;
                FunilWeb = ultimo.TotalEnfileiradosWeb;
                PendentesUltimoLote = ultimo.TotalEnfileiradosWeb;

                FunilOfflinePct = Math.Round(ultimo.TotalDescartadosOffline * 100.0 / ultimo.TotalImportados, 1);
                FunilCachePct = Math.Round(ultimo.TotalAtendidosPeloCache * 100.0 / ultimo.TotalImportados, 1);
                FunilWebPct = Math.Round(ultimo.TotalEnfileiradosWeb * 100.0 / ultimo.TotalImportados, 1);
                double economia = Math.Round((ultimo.TotalDescartadosOffline + ultimo.TotalAtendidosPeloCache) * 100.0 / ultimo.TotalImportados, 1);
                EconomiaConsultasWeb = $"{economia:F1}%";
            }
            else
            {
                NomeUltimoLote = "Nenhum lote processado ainda";
                FunilImportados = FunilOffline = FunilCache = FunilWeb = PendentesUltimoLote = 0;
                FunilOfflinePct = FunilCachePct = FunilWebPct = 0;
                EconomiaConsultasWeb = "0,0%";
            }

            MensagemStatus = $"Base local sincronizada • Validade configurada: {AppServices.Settings.Atual.DiasValidadeCache} dias.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Falha ao carregar indicadores do Dashboard.", ex);
            MensagemStatus = $"Erro ao ler base local: {ex.Message}";
        }
    }

    [RelayCommand]
    private void NovoLote() => AppServices.NavegarParaCallback?.Invoke("triagem");

    [RelayCommand]
    private void AbrirMotor() => AppServices.NavegarParaCallback?.Invoke("motor");
}
