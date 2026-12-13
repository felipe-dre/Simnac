using System.IO.Compression;
using System.Text;
using Simnac.Core.Data;
using Simnac.Core.Models;

namespace Simnac.Tests;

public sealed class DuckDbTriagemOfflineServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-duckdb-{Guid.NewGuid():N}");

    public DuckDbTriagemOfflineServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ConsultarLoteOfflineAsync_SimplesZipIso88591_DeveClassificarPreservandoZeros()
    {
        string zipPath = Path.Combine(_tempDir, "Simples.zip");
        string cacheExtracao = Path.Combine(_tempDir, "cache_rfb");

        // Replica exatamente o formato real do arquivo F.K03200$W.SIMPLES.CSV.Dxxxxx da Receita Federal
        string conteudoCsv = string.Join("\n", new[]
        {
            "\"00000011\";\"S\";\"20070701\";\"00000000\";\"N\";\"00000000\";\"00000000\"",
            "\"00000022\";\"N\";\"20180101\";\"20191231\";\"N\";\"00000000\";\"00000000\"",
            "\"00000033\";\"S\";\"20200101\";\"00000000\";\"S\";\"20200101\";\"00000000\""
        });

        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("F.K03200$W.SIMPLES.CSV.D61114");
            await using var writer = new StreamWriter(entry.Open(), Encoding.Latin1);
            await writer.WriteAsync(conteudoCsv);
        }

        var service = new DuckDbTriagemOfflineService(cacheExtracao);
        Assert.True(await service.ValidarBaseAsync(zipPath));

        var mapa = await service.ConsultarLoteOfflineAsync(
            zipPath,
            new[] { "00000011", "00000022", "00000033", "99999999" });

        Assert.Equal(3, mapa.Count);
        Assert.Equal(StatusSimplesNacional.OptanteSimples, mapa["00000011"].ClassificarStatus());
        Assert.Equal(StatusSimplesNacional.NaoOptante, mapa["00000022"].ClassificarStatus());
        Assert.Equal(StatusSimplesNacional.Mei, mapa["00000033"].ClassificarStatus());
        Assert.False(mapa.ContainsKey("99999999"));

        long totalBase = await service.ContarRegistrosBaseAsync(zipPath);
        Assert.Equal(3, totalBase);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
