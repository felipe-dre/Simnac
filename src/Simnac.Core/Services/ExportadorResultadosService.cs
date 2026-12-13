using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Exporta os resultados consolidados (de um lote ou da base de empresas consultadas/filtradas)
/// em CSV (UTF-8 com BOM para Excel BR) e Excel (.xlsx), respeitando a seleção personalizada de colunas
/// e preservando zeros à esquerda nos CNPJs.
///
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class ExportadorResultadosService : IExportadorResultadosService
{
    private sealed record ColunaExportacao(
        string TituloExcel,
        string TituloCsv,
        bool ForcarTexto,
        Func<LinhaExportacaoUnificada, string> ExtrairValor);

    private sealed record LinhaExportacaoUnificada(
        string CnpjCompleto,
        string CnpjBasico,
        string RazaoSocial,
        StatusSimplesNacional StatusSimples,
        StatusRegimeIbsCbs StatusIbsCbs,
        string OrigemOuSituacao,
        string Observacao,
        DateTimeOffset DataAtualizacaoUtc,
        DetalhesConsultaPortal? Detalhes);

    public Task ExportarCsvAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null)
    {
        IEnumerable<LinhaExportacaoUnificada> linhas = itens.Select(ConverterItemFila);
        return ExportarLinhasCsvAsync(caminhoDestino, linhas, colunas ?? new ExportacaoColunasConfig(), cancellationToken);
    }

    public Task ExportarExcelAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null)
    {
        List<LinhaExportacaoUnificada> linhas = itens.Select(ConverterItemFila).ToList();
        return ExportarLinhasExcelAsync(caminhoDestino, linhas, colunas ?? new ExportacaoColunasConfig(), "Resultados Simnac", cancellationToken);
    }

    public Task ExportarBaseCsvAsync(
        string caminhoDestino,
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null)
    {
        IEnumerable<LinhaExportacaoUnificada> linhas = registros.Select(ConverterRegistroBase);
        return ExportarLinhasCsvAsync(caminhoDestino, linhas, colunas ?? new ExportacaoColunasConfig(), cancellationToken);
    }

    public Task ExportarBaseExcelAsync(
        string caminhoDestino,
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null)
    {
        List<LinhaExportacaoUnificada> linhas = registros.Select(ConverterRegistroBase).ToList();
        return ExportarLinhasExcelAsync(caminhoDestino, linhas, colunas ?? new ExportacaoColunasConfig(), "Empresas Consultadas", cancellationToken);
    }

    public static string TraduzirSimples(StatusSimplesNacional status) => status switch
    {
        StatusSimplesNacional.OptanteSimples => "Optante pelo Simples Nacional",
        StatusSimplesNacional.NaoOptante => "Não Optante",
        StatusSimplesNacional.Mei => "MEI (SIMEI)",
        StatusSimplesNacional.NaoEncontradoNaBaseOffline => "Não localizado na base mensal",
        _ => "A consultar"
    };

    public static string TraduzirIbsCbs(StatusRegimeIbsCbs status) => status switch
    {
        StatusRegimeIbsCbs.RegimeRegular => "Optante pelo Regime Regular (IBS/CBS)",
        StatusRegimeIbsCbs.RecolhimentoNoSimples => "Recolhimento no Simples Nacional",
        StatusRegimeIbsCbs.NaoAplicavel => "Não aplicável",
        _ => "Não verificado"
    };

    public static string TraduzirStatusFila(StatusItemFila status) => status switch
    {
        StatusItemFila.Concluido => "Consultado no Portal da Receita",
        StatusItemFila.DescartadoNaTriagem => "Identificado pela Base Mensal da Receita",
        StatusItemFila.IgnoradoPeloCache => "Reaproveitado de consulta recente",
        StatusItemFila.AguardandoCaptcha => "Aguardando verificação de segurança",
        StatusItemFila.EmConsulta => "Em consulta",
        StatusItemFila.Erro => "Erro na consulta",
        _ => "Pendente de consulta"
    };

    private static LinhaExportacaoUnificada ConverterItemFila(ItemFilaConsulta item) => new(
        CnpjCompleto: item.CnpjCompleto,
        CnpjBasico: item.CnpjBasico,
        RazaoSocial: item.RazaoSocial ?? string.Empty,
        StatusSimples: item.StatusSimples,
        StatusIbsCbs: item.StatusIbsCbs,
        OrigemOuSituacao: TraduzirStatusFila(item.StatusFila),
        Observacao: item.MensagemErro ?? string.Empty,
        DataAtualizacaoUtc: item.AtualizadoEmUtc,
        Detalhes: item.Detalhes);

    private static LinhaExportacaoUnificada ConverterRegistroBase(RegistroCacheEmpresa reg) => new(
        CnpjCompleto: reg.CnpjCompleto,
        CnpjBasico: reg.CnpjBasico,
        RazaoSocial: reg.RazaoSocial ?? string.Empty,
        StatusSimples: reg.StatusSimples,
        StatusIbsCbs: reg.StatusIbsCbs,
        OrigemOuSituacao: reg.Origem == OrigemResultado.PortalReceitaWebView
            ? "Portal da Receita Federal"
            : "Base Mensal da Receita",
        Observacao: reg.Observacao ?? string.Empty,
        DataAtualizacaoUtc: reg.UltimaVerificacaoUtc,
        Detalhes: reg.Detalhes);

    private static List<ColunaExportacao> MontarColunasAtivas(ExportacaoColunasConfig cfg)
    {
        var lista = new List<ColunaExportacao>();

        if (cfg.IncluirCnpjCompleto)
            lista.Add(new("CNPJ Completo", "CNPJ_Completo", true, r => r.CnpjCompleto));

        if (cfg.IncluirCnpjBasico)
            lista.Add(new("CNPJ Básico", "CNPJ_Basico", true, r => r.CnpjBasico));

        if (cfg.IncluirRazaoSocial)
            lista.Add(new("Razão Social", "Razao_Social", false, r => r.RazaoSocial));

        if (cfg.IncluirSituacaoSimples)
            lista.Add(new("Situação no Simples Nacional", "Situacao_Simples_Nacional", false,
                r => !string.IsNullOrWhiteSpace(r.Detalhes?.SituacaoSimplesTexto)
                    ? r.Detalhes.SituacaoSimplesTexto
                    : TraduzirSimples(r.StatusSimples)));

        if (cfg.IncluirSituacaoSimei)
            lista.Add(new("Situação no SIMEI", "Situacao_SIMEI", false,
                r => !string.IsNullOrWhiteSpace(r.Detalhes?.SituacaoSimeiTexto)
                    ? r.Detalhes.SituacaoSimeiTexto
                    : r.StatusSimples == StatusSimplesNacional.Mei ? "Enquadrado no SIMEI" : "Não informado"));

        if (cfg.IncluirResumoIbsCbs)
            lista.Add(new("Resumo IBS/CBS", "Resumo_IBS_CBS", false, r => TraduzirIbsCbs(r.StatusIbsCbs)));

        if (cfg.IncluirSituacaoIbs)
            lista.Add(new("Regime Regular do IBS", "Regime_Regular_IBS", false,
                r => r.Detalhes?.SituacaoIbsTexto ?? string.Empty));

        if (cfg.IncluirSituacaoCbs)
            lista.Add(new("Regime Regular da CBS", "Regime_Regular_CBS", false,
                r => r.Detalhes?.SituacaoCbsTexto ?? string.Empty));

        if (cfg.IncluirPeriodosAnterioresSimples)
            lista.Add(new("Períodos Anteriores (Simples Nacional)", "Periodos_Anteriores_Simples", false,
                r => r.Detalhes?.PeriodosAnterioresSimples ?? string.Empty));

        if (cfg.IncluirPeriodosAnterioresSimei)
            lista.Add(new("Períodos Anteriores (SIMEI)", "Periodos_Anteriores_SIMEI", false,
                r => r.Detalhes?.PeriodosAnterioresSimei ?? string.Empty));

        if (cfg.IncluirPeriodosAnterioresIbsCbs)
            lista.Add(new("Períodos Anteriores (IBS/CBS)", "Periodos_Anteriores_IBS_CBS", false,
                r => r.Detalhes?.PeriodosAnterioresIbsCbs ?? string.Empty));

        if (cfg.IncluirEventosFuturosSimples)
            lista.Add(new("Eventos Futuros (Simples Nacional)", "Eventos_Futuros_Simples", false,
                r => r.Detalhes?.EventosFuturosSimples ?? string.Empty));

        if (cfg.IncluirEventosFuturosSimei)
            lista.Add(new("Eventos Futuros (SIMEI)", "Eventos_Futuros_SIMEI", false,
                r => r.Detalhes?.EventosFuturosSimei ?? string.Empty));

        if (cfg.IncluirEventosFuturosIbsCbs)
            lista.Add(new("Eventos Futuros (IBS/CBS)", "Eventos_Futuros_IBS_CBS", false,
                r => r.Detalhes?.EventosFuturosIbsCbs ?? string.Empty));

        if (cfg.IncluirPeriodosMeiTac)
            lista.Add(new("Períodos MEI Transportador Autônomo", "Periodos_MEI_TAC", false,
                r => r.Detalhes?.PeriodosMeiTac ?? string.Empty));

        if (cfg.IncluirOrigemOuSituacao)
            lista.Add(new("Origem / Situação", "Origem_Situacao", false, r => r.OrigemOuSituacao));

        if (cfg.IncluirObservacao)
            lista.Add(new("Observação", "Observacao", false, r => r.Observacao));

        if (cfg.IncluirDataAtualizacao)
            lista.Add(new("Data da Consulta", "Data_Consulta", false,
                r => r.DataAtualizacaoUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)));

        // Garante ao menos CNPJ Completo caso o usuário desmarque todas as opções.
        if (lista.Count == 0)
        {
            lista.Add(new("CNPJ Completo", "CNPJ_Completo", true, r => r.CnpjCompleto));
        }

        return lista;
    }

    private static async Task ExportarLinhasCsvAsync(
        string caminhoDestino,
        IEnumerable<LinhaExportacaoUnificada> linhas,
        ExportacaoColunasConfig config,
        CancellationToken cancellationToken)
    {
        GarantirDiretorio(caminhoDestino);
        List<ColunaExportacao> colunas = MontarColunasAtivas(config);

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', colunas.Select(c => c.TituloCsv)));

        foreach (LinhaExportacaoUnificada linha in linhas)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.AppendLine(string.Join(';', colunas.Select(c => EscaparCsv(c.ExtrairValor(linha)))));
        }

        // UTF-8 com BOM garante abertura correta de acentos e delimitador ';' no Microsoft Excel em PT-BR.
        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await File.WriteAllTextAsync(caminhoDestino, sb.ToString(), utf8Bom, cancellationToken);
    }

    private static Task ExportarLinhasExcelAsync(
        string caminhoDestino,
        List<LinhaExportacaoUnificada> linhas,
        ExportacaoColunasConfig config,
        string nomeAba,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            GarantirDiretorio(caminhoDestino);
            List<ColunaExportacao> colunas = MontarColunasAtivas(config);

            using var workbook = new XLWorkbook();
            IXLWorksheet ws = workbook.Worksheets.Add(nomeAba);

            for (int c = 0; c < colunas.Count; c++)
            {
                IXLCell cell = ws.Cell(1, c + 1);
                cell.Value = colunas[c].TituloExcel;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2F6");

                if (colunas[c].ForcarTexto)
                {
                    ws.Column(c + 1).Style.NumberFormat.Format = "@";
                }
            }

            int row = 2;
            foreach (LinhaExportacaoUnificada item in linhas)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int c = 0; c < colunas.Count; c++)
                {
                    string valor = colunas[c].ExtrairValor(item);
                    IXLCell celula = ws.Cell(row, c + 1);
                    if (IniciaComCaractereDeFormula(valor))
                    {
                        // Garante que o Excel trate textos iniciados por =, +, - ou @ como texto literal (previne Formula Injection).
                        celula.Style.IncludeQuotePrefix = true;
                    }
                    celula.Value = valor;
                }

                row++;
            }

            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents(1, 500, 12, 65);
            workbook.SaveAs(caminhoDestino);
        }, cancellationToken);
    }

    private static void GarantirDiretorio(string caminhoDestino)
    {
        string? dir = Path.GetDirectoryName(caminhoDestino);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static string EscaparCsv(string valor)
    {
        string limpo = valor.Replace("\r", " ").Replace("\n", " ").Replace("\"", "\"\"");
        if (IniciaComCaractereDeFormula(limpo))
        {
            // Neutraliza Formula Injection no Excel ao abrir arquivos CSV com campos externos.
            limpo = "'" + limpo;
        }
        return $"\"{limpo}\"";
    }

    private static bool IniciaComCaractereDeFormula(string valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return false;
        }

        char primeiro = valor[0];
        return primeiro is '=' or '+' or '-' or '@';
    }
}
