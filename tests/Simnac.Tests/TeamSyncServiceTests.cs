using Microsoft.Data.Sqlite;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Tests;

/// <summary>
/// Testes unitários da sincronização compartilhada via pasta SharePoint/OneDrive:
/// estrutura de pastas, publicação imutável, regra Last-Write-Wins e consolidação automática.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class TeamSyncServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-sync-{Guid.NewGuid():N}");

    public TeamSyncServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void InicializarEstruturaCompartilhada_DeveCriarTodasAsSubpastasELeiaMe()
    {
        string pastaSharePoint = Path.Combine(_tempDir, "BaseSimnac");
        var repo = new SqliteCacheRepository(Path.Combine(_tempDir, "local.db"));
        var sync = new TeamSyncService(repo);

        sync.InicializarEstruturaCompartilhada(pastaSharePoint);

        Assert.True(Directory.Exists(Path.Combine(pastaSharePoint, TeamSyncService.PastaBaseMensal)));
        Assert.True(Directory.Exists(Path.Combine(pastaSharePoint, TeamSyncService.PastaConsultas)));
        Assert.True(Directory.Exists(Path.Combine(pastaSharePoint, TeamSyncService.PastaConsolidado)));
        Assert.True(Directory.Exists(Path.Combine(pastaSharePoint, TeamSyncService.PastaAtualizacoes)));
        Assert.True(File.Exists(Path.Combine(pastaSharePoint, "LEIA-ME.txt")));
    }

    [Fact]
    public async Task PublicarESincronizar_DeveAplicarLastWriteWinsEPreservarDetalhes()
    {
        string pastaSharePoint = Path.Combine(_tempDir, "SharePoint");
        Directory.CreateDirectory(pastaSharePoint);
        var repoMaria = new SqliteCacheRepository(Path.Combine(_tempDir, "maria.db"));
        var repoJoao = new SqliteCacheRepository(Path.Combine(_tempDir, "joao.db"));

        var syncMaria = new TeamSyncService(repoMaria);
        var syncJoao = new TeamSyncService(repoJoao);

        DateTimeOffset maisRecente = DateTimeOffset.UtcNow;
        DateTimeOffset maisAntigo = maisRecente.AddDays(-10);

        // 1) Maria publica consulta mais recente com detalhes (+ Mais informações)
        var regMaria = new RegistroCacheEmpresa(
            CnpjCompleto: "00123456000199",
            CnpjBasico: "00123456",
            RazaoSocial: "EMPRESA ALPHA LTDA",
            StatusSimples: StatusSimplesNacional.OptanteSimples,
            StatusIbsCbs: StatusRegimeIbsCbs.RegimeRegular,
            Origem: OrigemResultado.PortalReceitaWebView,
            UltimaVerificacaoUtc: maisRecente,
            Detalhes: new DetalhesConsultaPortal(
                SituacaoIbsTexto: "Optante desde 01/01/2026",
                EventosFuturosIbsCbs: "Não Existem"));

        ResultadoPublicacaoEquipe pubMaria = await syncMaria.PublicarConsultasAsync(pastaSharePoint, new[] { regMaria }, "Maria");
        Assert.True(pubMaria.Publicado);
        Assert.NotNull(pubMaria.CaminhoArquivoGerado);

        // 2) João já tem um registro mais antigo no seu PC e também recebe um arquivo mais antigo na pasta
        await repoJoao.InicializarAsync();
        await repoJoao.SalvarCacheEmLoteAsync(new[]
        {
            new RegistroCacheEmpresa(
                CnpjCompleto: "00123456000199",
                CnpjBasico: "00123456",
                RazaoSocial: "EMPRESA ALPHA ANTIGA",
                StatusSimples: StatusSimplesNacional.OptanteSimples,
                StatusIbsCbs: StatusRegimeIbsCbs.RecolhimentoNoSimples,
                Origem: OrigemResultado.PortalReceitaWebView,
                UltimaVerificacaoUtc: maisAntigo)
        });

        ResultadoSincronizacaoEquipe resJoao = await syncJoao.SincronizarEConsolidarAsync(pastaSharePoint);
        Assert.Equal(1, resJoao.ArquivosImportados);

        var mapa = await repoJoao.ObterCachePorCnpjsAsync(new[] { "00123456000199" });
        Assert.Equal(StatusRegimeIbsCbs.RegimeRegular, mapa["00123456000199"].StatusIbsCbs);
        Assert.Equal("Optante desde 01/01/2026", mapa["00123456000199"].Detalhes?.SituacaoIbsTexto);

        // 3) Se alguém publicar um registro ainda mais antigo, NÃO pode sobrescrever o mais recente de João!
        var regAntigo = regMaria with
        {
            StatusIbsCbs = StatusRegimeIbsCbs.RecolhimentoNoSimples,
            UltimaVerificacaoUtc = maisAntigo.AddDays(-5)
        };
        await syncMaria.PublicarConsultasAsync(pastaSharePoint, new[] { regAntigo }, "ColegaOffline");
        await syncJoao.SincronizarEConsolidarAsync(pastaSharePoint);

        var mapaPosAntigo = await repoJoao.ObterCachePorCnpjsAsync(new[] { "00123456000199" });
        Assert.Equal(StatusRegimeIbsCbs.RegimeRegular, mapaPosAntigo["00123456000199"].StatusIbsCbs);
    }

    [Fact]
    public async Task SincronizarEConsolidar_ComTresOuMaisDeltas_DeveConsolidarELimparConsultas()
    {
        string pastaSharePoint = Path.Combine(_tempDir, "SharePointConsolidacao");
        Directory.CreateDirectory(pastaSharePoint);
        var repoA = new SqliteCacheRepository(Path.Combine(_tempDir, "a.db"));
        var repoB = new SqliteCacheRepository(Path.Combine(_tempDir, "b.db"));

        var syncA = new TeamSyncService(repoA);
        var syncB = new TeamSyncService(repoB);

        DateTimeOffset agora = DateTimeOffset.UtcNow;

        await syncA.PublicarConsultasAsync(pastaSharePoint, new[]
        {
            new RegistroCacheEmpresa("00000001000101", "00000001", "Empresa 1", StatusSimplesNacional.OptanteSimples, StatusRegimeIbsCbs.RegimeRegular, OrigemResultado.PortalReceitaWebView, agora)
        }, "Ana");

        await syncA.PublicarConsultasAsync(pastaSharePoint, new[]
        {
            new RegistroCacheEmpresa("00000002000102", "00000002", "Empresa 2", StatusSimplesNacional.NaoOptante, StatusRegimeIbsCbs.NaoAplicavel, OrigemResultado.TriagemOffline, agora)
        }, "Bruno");

        await syncA.PublicarConsultasAsync(pastaSharePoint, new[]
        {
            new RegistroCacheEmpresa("00000003000103", "00000003", "Empresa 3", StatusSimplesNacional.Mei, StatusRegimeIbsCbs.NaoAplicavel, OrigemResultado.PortalReceitaWebView, agora)
        }, "Carla");

        // Com 3 arquivos pendentes em consultas\ e margem zero (teste), a consolidação automática deve disparar.
        ResultadoSincronizacaoEquipe res = await syncB.SincronizarEConsolidarAsync(
            pastaSharePoint,
            forcarConsolidacao: false,
            idadeMinimaSeguranca: TimeSpan.Zero);

        Assert.True(res.ConsolidacaoExecutada);
        Assert.Equal(3, res.ArquivosConsolidadosRemovidos);

        string[] restantesConsultas = Directory.GetFiles(Path.Combine(pastaSharePoint, TeamSyncService.PastaConsultas), "*.jsonl");
        string[] snapshots = Directory.GetFiles(Path.Combine(pastaSharePoint, TeamSyncService.PastaConsolidado), "*.jsonl");

        Assert.Empty(restantesConsultas);
        Assert.Single(snapshots);
        Assert.Equal(3, await repoB.ContarTotalCacheAsync());
    }

    [Fact]
    public async Task FilaPublicacaoPendente_DevePersistirListarERemoverAposEnvio()
    {
        var repo = new SqliteCacheRepository(Path.Combine(_tempDir, "fila_pendente.db"));
        await repo.InicializarAsync();

        string pastaEquipe = @"C:\SharePoint\Simnac";
        var reg = new RegistroCacheEmpresa(
            "00112233000144", "00112233", "EMPRESA OFFLINE LTDA",
            StatusSimplesNacional.OptanteSimples, StatusRegimeIbsCbs.RegimeRegular,
            OrigemResultado.PortalReceitaWebView, DateTimeOffset.UtcNow);

        await repo.EnfileirarPublicacaoPendenteAsync(pastaEquipe, new[] { reg });
        var pendentes = await repo.ListarPublicacoesPendentesAsync(pastaEquipe);
        Assert.Single(pendentes);
        Assert.Equal("00112233000144", pendentes[0].CnpjCompleto);

        await repo.RemoverPublicacoesPendentesAsync(pastaEquipe, new[] { "00112233000144" });
        Assert.Empty(await repo.ListarPublicacoesPendentesAsync(pastaEquipe));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
