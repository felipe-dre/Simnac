using ClosedXML.Excel;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Tests;

public sealed class ExportadorResultadosServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-export-{Guid.NewGuid():N}");

    public ExportadorResultadosServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ExportarCsvEExcel_DevePreservarZerosAEsquerdaNoCnpj()
    {
        var itens = new[]
        {
            new ItemFilaConsulta(
                Id: 1,
                LoteId: 10,
                CnpjCompleto: "00123456000199",
                CnpjBasico: "00123456",
                RazaoSocial: "Empresa Teste Ltda",
                StatusFila: StatusItemFila.Concluido,
                StatusSimples: StatusSimplesNacional.OptanteSimples,
                StatusIbsCbs: StatusRegimeIbsCbs.RegimeRegular,
                Tentativas: 1,
                MensagemErro: null,
                AtualizadoEmUtc: DateTimeOffset.UtcNow)
        };

        var exportador = new ExportadorResultadosService();
        string csvPath = Path.Combine(_tempDir, "resultado.csv");
        string xlsxPath = Path.Combine(_tempDir, "resultado.xlsx");

        await exportador.ExportarCsvAsync(csvPath, itens);
        await exportador.ExportarExcelAsync(xlsxPath, itens);

        string conteudoCsv = await File.ReadAllTextAsync(csvPath);
        Assert.Contains("\"00123456000199\";\"00123456\"", conteudoCsv);

        using var wb = new XLWorkbook(xlsxPath);
        var ws = wb.Worksheet(1);
        Assert.Equal("00123456000199", ws.Cell(2, 1).GetString());
        Assert.Equal("00123456", ws.Cell(2, 2).GetString());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
