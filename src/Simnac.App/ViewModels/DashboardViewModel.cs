using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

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
/// ViewModel da tela Visão Geral (indicadores contábeis, status da base mensal da Receita e histórico de lotes).
/// Autor: Felipe S — 2026-12-13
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
    private string _nomeUltimoLote = "Nenhuma planilha analisada ainda";

    [ObservableProperty]
    private int _funilImportados;

    [ObservableProperty]
    private int _funilOffline;

    [ObservableProperty]
    private int _funilCache;

    [ObservableProperty]
    private int _funilWeb;

    [ObservableProperty]
    private double _funilImportadosPct;

    [ObservableProperty]
    private double _funilOfflinePct;

    [ObservableProperty]
    private double _funilCachePct;

    [ObservableProperty]
    private double _funilWebPct;

    [ObservableProperty]
    private string _statusBaseMensal = "Verificando base mensal da Receita...";

    [ObservableProperty]
    private string _totalEmpresasBaseMensal = "—";

    [ObservableProperty]
    private string _detalheBaseMensal = "Base mensal da Receita Federal";

    [ObservableProperty]
    private string _mensagemStatus = "Carregando informações...";

    public ObservableCollection<LoteResumoItem> LotesRecentes { get; } = new();

    [RelayCommand]
    public async Task CarregarAsync()
    {
        try
        {
            await AppServices.CacheRepository.InicializarAsync();
            TotalEmpresasNoCache = await AppServices.CacheRepository.ContarTotalCacheAsync();

            IReadOnlyList<RegistroCacheEmpresa> amostraCache = await AppServices.CacheRepository.ListarCacheAsync(null, limite: 50000);
            TotalSimplesIbsCbsRegular = amostraCache.Count(r =>
                r.StatusSimples == StatusSimplesNacional.OptanteSimples &&
                r.StatusIbsCbs == StatusRegimeIbsCbs.RegimeRegular);

            RegistroBaseReceitaLocal? baseLocal = await AppServices.BaseReceitaUpdater.ObterBaseLocalAsync();
            string? caminhoBase = !string.IsNullOrWhiteSpace(AppServices.Settings.Atual.CaminhoBaseSimples)
                ? AppServices.Settings.Atual.CaminhoBaseSimples
                : baseLocal?.CaminhoArquivo;

            EstadoBaseSelecionada estadoBase = EstadoBaseSelecionada.Avaliar(
                caminhoBase,
                baseLocal,
                AppServices.Settings.Atual.PastaCompartilhadaEquipe);

            if (estadoBase.Disponivel && !string.IsNullOrWhiteSpace(estadoBase.CaminhoArquivo))
            {
                string mesAtual = DateTime.Now.ToString("yyyy-MM");
                bool mesVirou = !string.IsNullOrWhiteSpace(estadoBase.Competencia)
                    && ArquivoBaseMensal.CompararCompetencias(estadoBase.Competencia, mesAtual) < 0;
                double tamanhoMb = (estadoBase.TamanhoBytes ?? 0) / (1024.0 * 1024.0);
                string origemBase = estadoBase.EhBaseCompartilhada ? "Pasta da equipe" : "Local";

                StatusBaseMensal = mesVirou
                    ? $"Base Mensal ({origemBase}): {estadoBase.CompetenciaExibicao} ({estadoBase.NomeArquivo} • {tamanhoMb:F0} MB) — verifique se há nova base do mês em Configurações"
                    : $"Base Mensal ({origemBase}): {estadoBase.CompetenciaExibicao} ({estadoBase.NomeArquivo} • {tamanhoMb:F0} MB)";

                if (estadoBase.TotalRegistros is > 0)
                {
                    TotalEmpresasBaseMensal = estadoBase.TotalRegistros.Value.ToString("N0");
                    DetalheBaseMensal = $"{estadoBase.CompetenciaExibicao} • {origemBase} ({tamanhoMb:F0} MB)";
                }
                else
                {
                    TotalEmpresasBaseMensal = "Calculando...";
                    DetalheBaseMensal = $"Contando registros de {estadoBase.NomeArquivo}...";
                    _ = CalcularESalvarTotalBaseMensalAsync(estadoBase, baseLocal);
                }
            }
            else
            {
                StatusBaseMensal = "Base Mensal da Receita ainda não baixada — baixe em Configurações para agilizar suas consultas.";
                TotalEmpresasBaseMensal = "Não baixada";
                DetalheBaseMensal = "Clique em Gerenciar Base do Mês";
            }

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

                FunilImportadosPct = 100;
                FunilOfflinePct = Math.Round(ultimo.TotalDescartadosOffline * 100.0 / ultimo.TotalImportados, 1);
                FunilCachePct = Math.Round(ultimo.TotalAtendidosPeloCache * 100.0 / ultimo.TotalImportados, 1);
                FunilWebPct = Math.Round(ultimo.TotalEnfileiradosWeb * 100.0 / ultimo.TotalImportados, 1);
                double economia = Math.Round((ultimo.TotalDescartadosOffline + ultimo.TotalAtendidosPeloCache) * 100.0 / ultimo.TotalImportados, 1);
                EconomiaConsultasWeb = $"{economia:F1}%";
            }
            else
            {
                NomeUltimoLote = "Nenhuma planilha analisada ainda";
                FunilImportados = FunilOffline = FunilCache = FunilWeb = PendentesUltimoLote = 0;
                FunilImportadosPct = FunilOfflinePct = FunilCachePct = FunilWebPct = 0;
                EconomiaConsultasWeb = "0,0%";
            }

            MensagemStatus = $"Consultas salvas permanecem válidas por {AppServices.Settings.Atual.DiasValidadeCache} dias.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Falha ao carregar indicadores da Visão Geral.", ex);
            MensagemStatus = $"Não foi possível carregar os dados: {ex.Message}";
        }
    }

    [RelayCommand]
    private void NovoLote() => AppServices.NavegarParaCallback?.Invoke("triagem");

    [RelayCommand]
    private void AbrirMotor() => AppServices.NavegarParaCallback?.Invoke("motor");

    [RelayCommand]
    private void AbrirEmpresas() => AppServices.NavegarParaCallback?.Invoke("cache");

    [RelayCommand]
    private void AbrirConfiguracoes() => AppServices.NavegarParaCallback?.Invoke("configuracoes");

    private async Task CalcularESalvarTotalBaseMensalAsync(EstadoBaseSelecionada estadoBase, RegistroBaseReceitaLocal? baseLocal)
    {
        if (string.IsNullOrWhiteSpace(estadoBase.CaminhoArquivo))
        {
            return;
        }

        try
        {
            long total = await Task.Run(() => AppServices.TriagemOffline.ContarRegistrosBaseAsync(estadoBase.CaminhoArquivo));
            if (total > 0)
            {
                if (estadoBase.MetadadoCorresponde && baseLocal is not null)
                {
                    await AppServices.CacheRepository.AtualizarTotalRegistrosBaseReceitaAsync(baseLocal.Id, total);
                }

                double tamanhoMb = (estadoBase.TamanhoBytes ?? 0) / (1024.0 * 1024.0);
                string origemBase = estadoBase.EhBaseCompartilhada ? "Pasta da equipe" : "Local";
                TotalEmpresasBaseMensal = total.ToString("N0");
                DetalheBaseMensal = $"{estadoBase.CompetenciaExibicao} • {origemBase} ({tamanhoMb:F0} MB)";
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao contar registros da Base Mensal da Receita.", ex);
            TotalEmpresasBaseMensal = "—";
        }
    }
}
