using Microsoft.Data.Sqlite;
using Simnac.Core.Data;
using Simnac.Core.Models;

namespace Simnac.Tests;

public sealed class SqliteCacheRepositoryTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-sqlite-{Guid.NewGuid():N}");

    public SqliteCacheRepositoryTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task SalvarEConsultarCache_DeveRespeitarJanelaDeValidadeEPreservarZeros()
    {
        string dbPath = Path.Combine(_tempDir, "simnac_test.db");
        var repo = new SqliteCacheRepository(dbPath);
        await repo.InicializarAsync();

        DateTimeOffset agora = DateTimeOffset.UtcNow;
        var recente = new RegistroCacheEmpresa(
            CnpjCompleto: "00111222000133",
            CnpjBasico: "00111222",
            RazaoSocial: "Empresa Recente",
            StatusSimples: StatusSimplesNacional.OptanteSimples,
            StatusIbsCbs: StatusRegimeIbsCbs.RegimeRegular,
            Origem: OrigemResultado.PortalReceitaWebView,
            UltimaVerificacaoUtc: agora.AddDays(-10));

        var vencido = new RegistroCacheEmpresa(
            CnpjCompleto: "00444555000166",
            CnpjBasico: "00444555",
            RazaoSocial: "Empresa Antiga",
            StatusSimples: StatusSimplesNacional.OptanteSimples,
            StatusIbsCbs: StatusRegimeIbsCbs.RecolhimentoNoSimples,
            Origem: OrigemResultado.PortalReceitaWebView,
            UltimaVerificacaoUtc: agora.AddDays(-45));

        await repo.SalvarCacheEmLoteAsync(new[] { recente, vencido });

        var mapa = await repo.ObterCachePorCnpjsAsync(new[] { "00111222000133", "00444555000166" });

        Assert.Equal(2, mapa.Count);
        Assert.True(mapa["00111222000133"].EstaValido(agora, diasValidade: 30));
        Assert.False(mapa["00444555000166"].EstaValido(agora, diasValidade: 30));
        Assert.True(mapa["00444555000166"].EstaValido(agora, diasValidade: 60));
        Assert.Equal(2, await repo.ContarTotalCacheAsync());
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
