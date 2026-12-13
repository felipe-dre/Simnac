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

    [Fact]
    public async Task ExportarBaseExcel_ComColunasPersonalizadasEDetalhesMaisInformacoes_DeveRespeitarSelecao()
    {
        var registros = new[]
        {
            new RegistroCacheEmpresa(
                CnpjCompleto: "07392253000105",
                CnpjBasico: "07392253",
                RazaoSocial: "LINDOLFO DO ESPIRITO SANTO E CIA LTDA",
                StatusSimples: StatusSimplesNacional.NaoOptante,
                StatusIbsCbs: StatusRegimeIbsCbs.NaoAplicavel,
                Origem: OrigemResultado.PortalReceitaWebView,
                UltimaVerificacaoUtc: DateTimeOffset.UtcNow,
                Detalhes: new DetalhesConsultaPortal(
                    SituacaoSimplesTexto: "NÃO optante pelo Simples Nacional",
                    SituacaoIbsTexto: "Não optante",
                    SituacaoCbsTexto: "Não optante",
                    PeriodosAnterioresSimples: "01/07/2007 | 23/04/2021 | Excluída por Ato Administrativo",
                    EventosFuturosIbsCbs: "Não Existem"))
        };

        var colunas = new ExportacaoColunasConfig
        {
            IncluirCnpjCompleto = true,
            IncluirCnpjBasico = false,
            IncluirRazaoSocial = true,
            IncluirSituacaoSimples = true,
            IncluirSituacaoSimei = false,
            IncluirResumoIbsCbs = false,
            IncluirSituacaoIbs = true,
            IncluirSituacaoCbs = false,
            IncluirPeriodosAnterioresSimples = true,
            IncluirPeriodosAnterioresSimei = false,
            IncluirPeriodosAnterioresIbsCbs = false,
            IncluirEventosFuturosSimples = false,
            IncluirEventosFuturosSimei = false,
            IncluirEventosFuturosIbsCbs = true,
            IncluirPeriodosMeiTac = false,
            IncluirOrigemOuSituacao = false,
            IncluirObservacao = false,
            IncluirDataAtualizacao = false
        };

        var exportador = new ExportadorResultadosService();
        string xlsxPath = Path.Combine(_tempDir, "base_personalizada.xlsx");
        await exportador.ExportarBaseExcelAsync(xlsxPath, registros, colunas: colunas);

        using var wb = new XLWorkbook(xlsxPath);
        var ws = wb.Worksheet(1);
        Assert.Equal("CNPJ Completo", ws.Cell(1, 1).GetString());
        Assert.Equal("Razão Social", ws.Cell(1, 2).GetString());
        Assert.Equal("Situação no Simples Nacional", ws.Cell(1, 3).GetString());
        Assert.Equal("Regime Regular do IBS", ws.Cell(1, 4).GetString());
        Assert.Equal("Períodos Anteriores (Simples Nacional)", ws.Cell(1, 5).GetString());
        Assert.Equal("Eventos Futuros (IBS/CBS)", ws.Cell(1, 6).GetString());
        Assert.Equal(string.Empty, ws.Cell(1, 7).GetString());

        Assert.Equal("07392253000105", ws.Cell(2, 1).GetString());
        Assert.Contains("01/07/2007", ws.Cell(2, 5).GetString());
        Assert.Equal("Não Existem", ws.Cell(2, 6).GetString());
    }

    [Fact]
    public async Task ExportarCsv_DeveNeutralizarFormulaInjectionEmCamposExternos()
    {
        var itens = new[]
        {
            new ItemFilaConsulta(
                Id: 1,
                LoteId: 1,
                CnpjCompleto: "00123456000199",
                CnpjBasico: "00123456",
                RazaoSocial: "=HYPERLINK(\"http://malicioso\",\"Clique\")",
                StatusFila: StatusItemFila.Concluido,
                StatusSimples: StatusSimplesNacional.OptanteSimples,
                StatusIbsCbs: StatusRegimeIbsCbs.RecolhimentoNoSimples,
                Tentativas: 1,
                MensagemErro: "+TESTE",
                AtualizadoEmUtc: DateTimeOffset.UtcNow)
        };

        var exportador = new ExportadorResultadosService();
        string csvPath = Path.Combine(_tempDir, "seguro.csv");
        await exportador.ExportarCsvAsync(csvPath, itens);

        string csv = await File.ReadAllTextAsync(csvPath);
        Assert.Contains("\"'=HYPERLINK", csv);
        Assert.Contains("\"'+TESTE\"", csv);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
