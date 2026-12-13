using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Exporta os resultados consolidados em CSV (UTF-8 com BOM para Excel BR) e Excel (.xlsx),
/// forçando as colunas de CNPJ como texto para evitar perda de zeros à esquerda.
/// </summary>
public sealed class ExportadorResultadosService : IExportadorResultadosService
{
    public async Task ExportarCsvAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default)
    {
        GarantirDiretorio(caminhoDestino);

        var sb = new StringBuilder();
        sb.AppendLine("CNPJ_Completo;CNPJ_Basico;Razao_Social;Status_Fila;Status_Simples;Status_IBS_CBS;Tentativas;Mensagem_Erro;Atualizado_Em_UTC");

        foreach (ItemFilaConsulta item in itens)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.Append(EscaparCsv(item.CnpjCompleto)).Append(';')
              .Append(EscaparCsv(item.CnpjBasico)).Append(';')
              .Append(EscaparCsv(item.RazaoSocial ?? string.Empty)).Append(';')
              .Append(EscaparCsv(item.StatusFila.ToString())).Append(';')
              .Append(EscaparCsv(item.StatusSimples.ToString())).Append(';')
              .Append(EscaparCsv(item.StatusIbsCbs.ToString())).Append(';')
              .Append(item.Tentativas.ToString(CultureInfo.InvariantCulture)).Append(';')
              .Append(EscaparCsv(item.MensagemErro ?? string.Empty)).Append(';')
              .Append(EscaparCsv(item.AtualizadoEmUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
              .AppendLine();
        }

        // UTF-8 com BOM garante abertura correta de acentos e delimitador ';' no Microsoft Excel em PT-BR.
        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await File.WriteAllTextAsync(caminhoDestino, sb.ToString(), utf8Bom, cancellationToken);
    }

    public Task ExportarExcelAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            GarantirDiretorio(caminhoDestino);

            using var workbook = new XLWorkbook();
            IXLWorksheet ws = workbook.Worksheets.Add("Resultados Simnac");

            string[] cabecalhos =
            {
                "CNPJ Completo",
                "CNPJ Básico",
                "Razão Social",
                "Status Fila",
                "Simples Nacional",
                "Regime Regular IBS/CBS",
                "Tentativas",
                "Observação / Erro",
                "Atualizado Em (UTC)"
            };

            for (int c = 0; c < cabecalhos.Length; c++)
            {
                IXLCell cell = ws.Cell(1, c + 1);
                cell.Value = cabecalhos[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2F6");
            }

            // Força formato texto nas colunas de CNPJ para preservar zeros à esquerda e CNPJ alfanumérico.
            ws.Column(1).Style.NumberFormat.Format = "@";
            ws.Column(2).Style.NumberFormat.Format = "@";

            int linha = 2;
            foreach (ItemFilaConsulta item in itens)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ws.Cell(linha, 1).Value = item.CnpjCompleto;
                ws.Cell(linha, 2).Value = item.CnpjBasico;
                ws.Cell(linha, 3).Value = item.RazaoSocial ?? string.Empty;
                ws.Cell(linha, 4).Value = item.StatusFila.ToString();
                ws.Cell(linha, 5).Value = item.StatusSimples.ToString();
                ws.Cell(linha, 6).Value = item.StatusIbsCbs.ToString();
                ws.Cell(linha, 7).Value = item.Tentativas;
                ws.Cell(linha, 8).Value = item.MensagemErro ?? string.Empty;
                ws.Cell(linha, 9).Value = item.AtualizadoEmUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                linha++;
            }

            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents();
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
        return $"\"{limpo}\"";
    }
}
