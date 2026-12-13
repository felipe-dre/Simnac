using ClosedXML.Excel;
using Simnac.Core.Services;

namespace Simnac.Tests;

public sealed class LoteImporterServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-import-{Guid.NewGuid():N}");

    public LoteImporterServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ImportarAsync_CsvComCabecalho_DeveNormalizarDeduplicarEReportarInvalidos()
    {
        string csvPath = Path.Combine(_tempDir, "lote.csv");
        await File.WriteAllTextAsync(csvPath, """
CNPJ;Razao Social
00.123.456/0001-99;Empresa Alfa Ltda
00123456000199;Empresa Alfa Duplicada
12.ABC.345/0001-10;Empresa Alfanumerica SA
999;Invalido Curto
""");

        var importer = new LoteImporterService();
        var resultado = await importer.ImportarAsync(csvPath);

        Assert.Equal(2, resultado.EmpresasValidas.Count);
        Assert.Equal(1, resultado.DuplicadosRemovidos);
        Assert.Single(resultado.LinhasInvalidas);
        Assert.Equal("00123456000199", resultado.EmpresasValidas[0].CnpjCompleto);
        Assert.Equal("00123456", resultado.EmpresasValidas[0].CnpjBasico);
        Assert.Equal("Empresa Alfa Ltda", resultado.EmpresasValidas[0].RazaoSocial);
        Assert.Equal("12ABC345000110", resultado.EmpresasValidas[1].CnpjCompleto);
    }

    [Fact]
    public async Task ImportarAsync_ExcelComCelulaNumerica_DeveRestaurarZerosAEsquerda()
    {
        string xlsxPath = Path.Combine(_tempDir, "lote.xlsx");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("CNPJs");
            ws.Cell(1, 1).Value = "CNPJ";
            ws.Cell(1, 2).Value = "Empresa";
            // Simula planilha onde o Excel removeu zeros à esquerda ao salvar como número
            ws.Cell(2, 1).Value = 123456000199d;
            ws.Cell(2, 2).Value = "Comercial Zero Esquerda";
            wb.SaveAs(xlsxPath);
        }

        var importer = new LoteImporterService();
        var resultado = await importer.ImportarAsync(xlsxPath);

        Assert.Single(resultado.EmpresasValidas);
        Assert.Equal("00123456000199", resultado.EmpresasValidas[0].CnpjCompleto);
        Assert.Equal("00123456", resultado.EmpresasValidas[0].CnpjBasico);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
