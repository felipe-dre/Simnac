using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Tests;

public sealed class OrquestradorTriagemServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-orq-{Guid.NewGuid():N}");

    public OrquestradorTriagemServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ExecutarTriagemAsync_DeveDescartarOfflineReaproveitarCacheEEnfileirarApenasResidual()
    {
        string csvLote = Path.Combine(_tempDir, "entrada.csv");
        await File.WriteAllTextAsync(csvLote, """
CNPJ;Razao
00000011000101;Optante Simples Novo
00000022000102;Lucro Presumido Fora
00000033000103;Microempreendedor MEI
00000044000104;Optante Ja Em Cache
00000055000105;Empresa Recem Aberta
""");

        string zipBase = Path.Combine(_tempDir, "Simples.zip");
        using (var archive = ZipFile.Open(zipBase, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("F.K03200$W.SIMPLES.CSV.D61114");
            await using var writer = new StreamWriter(entry.Open(), Encoding.Latin1);
            await writer.WriteAsync(string.Join("\n", new[]
            {
                "\"00000011\";\"S\";\"20200101\";\"00000000\";\"N\";\"00000000\";\"00000000\"",
                "\"00000022\";\"N\";\"20150101\";\"20191231\";\"N\";\"00000000\";\"00000000\"",
                "\"00000033\";\"S\";\"20210101\";\"00000000\";\"S\";\"20210101\";\"00000000\"",
                "\"00000044\";\"S\";\"20190101\";\"00000000\";\"N\";\"00000000\";\"00000000\""
            }));
        }

        string dbPath = Path.Combine(_tempDir, "simnac.db");
        var cacheRepo = new SqliteCacheRepository(dbPath);
        await cacheRepo.InicializarAsync();
        await cacheRepo.SalvarCacheEmLoteAsync(new[]
        {
            new RegistroCacheEmpresa(
                CnpjCompleto: "00000044000104",
                CnpjBasico: "00000044",
                RazaoSocial: "Optante Ja Em Cache",
                StatusSimples: StatusSimplesNacional.OptanteSimples,
                StatusIbsCbs: StatusRegimeIbsCbs.RegimeRegular,
                Origem: OrigemResultado.PortalReceitaWebView,
                UltimaVerificacaoUtc: DateTimeOffset.UtcNow.AddDays(-5))
        });

        var orquestrador = new OrquestradorTriagemService(
            new LoteImporterService(),
            new DuckDbTriagemOfflineService(Path.Combine(_tempDir, "rfb_cache")),
            cacheRepo);

        var resumo = await orquestrador.ExecutarTriagemAsync(
            csvLote,
            zipBase,
            new ConsultaQueueSettings
            {
                DiasValidadeCache = 30,
                ConsultarNaoEncontradosNaBaseOffline = true
            });

        Assert.Equal(5, resumo.Lote.TotalImportados);
        Assert.Equal(2, resumo.DescartadosNaoOptantesOuMei); // Não optante + MEI
        Assert.Equal(1, resumo.ReaproveitadosDoCache);       // 00000044000104
        Assert.Equal(2, resumo.PendentesParaWebView);        // 00000011000101 + 00000055000105 (recém aberta)

        var filaPendente = await cacheRepo.ListarItensFilaPorLoteAsync(resumo.Lote.Id, StatusItemFila.Pendente);
        Assert.Equal(2, filaPendente.Count);
    }

    public void Dispose()
    {
        // Libera locks do connection pool do Microsoft.Data.Sqlite antes de remover o diretório temporário no Windows.
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
