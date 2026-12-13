using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Simnac.App.Services;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.ViewModels;

/// <summary>
/// ViewModel da etapa "1. Analisar Planilha":
/// guia o usuário contábil desde a verificação da base mensal da Receita até o resumo claro
/// de quantos CNPJs já foram identificados e quantos precisam ir ao portal.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public partial class TriagemViewModel : ObservableObject
{
    private long? _ultimoLoteId;

    [ObservableProperty]
    private string _caminhoArquivoLote = string.Empty;

    [ObservableProperty]
    private string _nomeArquivoLoteSelecionado = "Nenhuma planilha selecionada";

    [ObservableProperty]
    private string _caminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;

    [ObservableProperty]
    private string _tituloBaseMensal = "Verificando Base Mensal da Receita...";

    [ObservableProperty]
    private string _resumoBaseLocal = "A base mensal permite identificar Não Optantes e MEIs em segundos.";

    [ObservableProperty]
    private bool _baseMensalPrecisaAtencao;

    [ObservableProperty]
    private string _resumoRegraValidade = $"Consultas feitas nos últimos {AppServices.Settings.Atual.DiasValidadeCache} dias são reaproveitadas automaticamente.";

    [ObservableProperty]
    private bool _estaProcessando;

    [ObservableProperty]
    private bool _possuiResultado;

    [ObservableProperty]
    private string _mensagemProgresso = "Selecione sua planilha Excel ou CSV e clique em 'Analisar Planilha'.";

    [ObservableProperty]
    private string _fraseResumoDidatico = "Após analisar sua planilha, você verá exatamente quantos CNPJs já estão identificados e quantos serão consultados na Receita.";

    [ObservableProperty]
    private string _detalheIgnoradosTexto = string.Empty;

    [ObservableProperty]
    private string _tempoExecucaoTexto = string.Empty;

    [ObservableProperty]
    private string _resumoValidos = "—";

    [ObservableProperty]
    private string _resumoDescartadosOffline = "—";

    [ObservableProperty]
    private string _resumoCache = "—";

    [ObservableProperty]
    private string _resumoFilaWeb = "—";

    [RelayCommand]
    private void IrParaMotorWebView() => AppServices.NavegarParaCallback?.Invoke("motor");

    [RelayCommand]
    private void IrParaConfiguracoes() => AppServices.NavegarParaCallback?.Invoke("configuracoes");

    public async Task CarregarEstadoBaseLocalAsync()
    {
        ResumoRegraValidade = $"Consultas feitas nos últimos {AppServices.Settings.Atual.DiasValidadeCache} dias são reaproveitadas automaticamente (ajustável em Configurações).";

        if (!string.IsNullOrWhiteSpace(AppServices.Settings.Atual.CaminhoBaseSimples))
        {
            CaminhoBaseSimples = AppServices.Settings.Atual.CaminhoBaseSimples;
        }

        try
        {
            RegistroBaseReceitaLocal? local = await AppServices.BaseReceitaUpdater.ObterBaseLocalAsync();
            if (local is not null && File.Exists(local.CaminhoArquivo))
            {
                string mesAtual = DateTime.Now.ToString("yyyy-MM");
                bool mesAnterior = string.CompareOrdinal(local.Competencia, mesAtual) < 0;

                TituloBaseMensal = $"Base Mensal da Receita instalada: {local.Competencia}";
                ResumoBaseLocal = mesAnterior
                    ? $"Atualizada em {local.BaixadoEmUtc.ToLocalTime():dd/MM/yyyy}. Como o mês já virou, recomendamos clicar em 'Atualizar Base do Mês' para verificar se a Receita publicou uma versão mais recente."
                    : $"Pronta para uso (baixada em {local.BaixadoEmUtc.ToLocalTime():dd/MM/yyyy}). Empresas Não Optantes e MEI serão identificadas automaticamente.";
                BaseMensalPrecisaAtencao = mesAnterior;

                if (string.IsNullOrWhiteSpace(CaminhoBaseSimples))
                {
                    CaminhoBaseSimples = local.CaminhoArquivo;
                }
            }
            else if (!string.IsNullOrWhiteSpace(CaminhoBaseSimples) && File.Exists(CaminhoBaseSimples))
            {
                TituloBaseMensal = $"Base Mensal selecionada: {Path.GetFileName(CaminhoBaseSimples)}";
                ResumoBaseLocal = "Arquivo manual pronto para uso na análise da planilha.";
                BaseMensalPrecisaAtencao = false;
            }
            else
            {
                TituloBaseMensal = "Base Mensal da Receita ainda não baixada";
                ResumoBaseLocal = "Clique em 'Atualizar Base do Mês' para baixar o arquivo oficial da Receita (Simples.zip) e evitar consultas desnecessárias.";
                BaseMensalPrecisaAtencao = true;
            }
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao carregar status da base local na tela Analisar Planilha.", ex);
        }
    }

    [RelayCommand]
    private async Task SelecionarLoteAsync()
    {
        string? caminho = await AppServices.FilePicker.SelecionarArquivoEntradaAsync(
            new[] { ".xlsx", ".csv", ".txt" });

        if (!string.IsNullOrWhiteSpace(caminho))
        {
            CaminhoArquivoLote = caminho;
            NomeArquivoLoteSelecionado = Path.GetFileName(caminho);
            MensagemProgresso = $"Planilha pronta: {NomeArquivoLoteSelecionado}. Clique em 'Analisar Planilha'.";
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
            MensagemProgresso = "Selecione uma planilha Excel (.xlsx) ou CSV antes de iniciar a análise.";
            return;
        }

        EstaProcessando = true;
        PossuiResultado = false;
        try
        {
            // Antes de analisar a planilha, sincroniza consultas recentes dos colegas no SharePoint/OneDrive.
            if (!string.IsNullOrWhiteSpace(AppServices.Settings.Atual.PastaCompartilhadaEquipe))
            {
                MensagemProgresso = "Sincronizando consultas recentes da equipe (SharePoint/OneDrive)...";
                await AppServices.SincronizarEquipeSeConfiguradoAsync();
            }

            var progresso = new Progress<string>(msg => MensagemProgresso = TraduzirMensagemProgresso(msg));
            ConsultaQueueSettings settings = AppServices.Settings.Atual.ParaQueueSettings();

            ResumoTriagemLote resumo = await AppServices.Orquestrador.ExecutarTriagemAsync(
                CaminhoArquivoLote,
                string.IsNullOrWhiteSpace(CaminhoBaseSimples) ? null : CaminhoBaseSimples,
                settings,
                progresso);

            _ultimoLoteId = resumo.Lote.Id;
            ResumoValidos = resumo.Lote.TotalImportados.ToString("N0");
            ResumoDescartadosOffline = resumo.DescartadosNaoOptantesOuMei.ToString("N0");
            ResumoCache = resumo.ReaproveitadosDoCache.ToString("N0");
            ResumoFilaWeb = resumo.PendentesParaWebView.ToString("N0");

            int totalJaIdentificados = resumo.DescartadosNaoOptantesOuMei + resumo.ReaproveitadosDoCache;
            FraseResumoDidatico = resumo.PendentesParaWebView > 0
                ? $"Você importou {resumo.Lote.TotalImportados:N0} CNPJs. Desses, {totalJaIdentificados:N0} já foram identificados automaticamente ({resumo.DescartadosNaoOptantesOuMei:N0} pela base mensal da Receita como Não Optantes/MEI e {resumo.ReaproveitadosDoCache:N0} de consultas recentes) e {resumo.PendentesParaWebView:N0} precisarão ser consultados no portal da Receita."
                : $"Você importou {resumo.Lote.TotalImportados:N0} CNPJs e todos os {totalJaIdentificados:N0} já foram identificados automaticamente! Você já pode exportar a planilha pronta abaixo.";

            int dup = resumo.Importacao.DuplicadosRemovidos;
            int inv = resumo.Importacao.LinhasInvalidas.Count;
            DetalheIgnoradosTexto = (dup > 0 || inv > 0)
                ? $"Observação: {dup:N0} CNPJ(s) duplicado(s) e {inv:N0} linha(s) inválida(s) foram ignorados automaticamente."
                : "Todos os CNPJs da planilha foram lidos sem duplicidades ou erros.";

            TempoExecucaoTexto = $"Lote #{resumo.Lote.Id} analisado em {resumo.TempoTriagemOffline.TotalSeconds:F1}s";
            PossuiResultado = true;

            AppServices.Logger.Info($"Análise concluída: {TempoExecucaoTexto} | Para consultar na Receita: {ResumoFilaWeb}");
            MensagemProgresso = resumo.PendentesParaWebView > 0
                ? "Análise concluída! Clique em 'Iniciar Consultas na Receita' para prosseguir ou exporte a planilha agora."
                : "Análise concluída! Todos os CNPJs já estão identificados e prontos para exportação.";
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro("Erro ao analisar planilha.", ex);
            MensagemProgresso = $"Não foi possível analisar a planilha: {ex.Message}";
        }
        finally
        {
            EstaProcessando = false;
        }
    }

    [RelayCommand]
    private async Task ExportarResultadoAtualExcelAsync()
    {
        if (!_ultimoLoteId.HasValue)
        {
            return;
        }

        string? destino = await AppServices.FilePicker.SelecionarDestinoExportacaoAsync(
            $"Simnac_Analise_Lote_{_ultimoLoteId.Value}",
            "Planilha Excel (.xlsx)",
            ".xlsx");

        if (string.IsNullOrWhiteSpace(destino))
        {
            return;
        }

        IReadOnlyList<ItemFilaConsulta> itens = await AppServices.CacheRepository.ListarItensFilaPorLoteAsync(_ultimoLoteId.Value);
        await AppServices.Exportador.ExportarExcelAsync(destino, itens, colunas: AppServices.Settings.Atual.ColunasExportacao);
        MensagemProgresso = $"Planilha Excel exportada com sucesso ({itens.Count:N0} empresas) em {Path.GetFileName(destino)}.";
    }

    private static string TraduzirMensagemProgresso(string msg)
    {
        if (msg.Contains("DuckDB", StringComparison.OrdinalIgnoreCase))
            return "Cruzando sua planilha com a Base Mensal da Receita Federal...";
        if (msg.Contains("SQLite", StringComparison.OrdinalIgnoreCase))
            return "Verificando empresas já consultadas recentemente...";
        if (msg.Contains("Extraindo base", StringComparison.OrdinalIgnoreCase))
            return "Preparando a Base Mensal da Receita pela primeira vez (pode levar alguns segundos)...";
        return msg;
    }
}
