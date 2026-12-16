using System.IO.Compression;
using System.Text.Json;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;
using Xunit;

namespace Simnac.Tests;

public sealed class InstaladorTests : IDisposable
{
    private readonly string _tempDir;

    public InstaladorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-inst-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignora falha de limpeza temporária.
        }
    }

    [Fact]
    public void ArquivoBaseMensal_DeveGerarEExtrairCompetenciaCorretamente()
    {
        string nome = ArquivoBaseMensal.GerarNomeArquivo("2026-12");
        Assert.Equal("Simples_12_2026.zip", nome);

        bool extraiu = ArquivoBaseMensal.TentarExtrairCompetencia(nome, out string competencia);
        Assert.True(extraiu);
        Assert.Equal("2026-12", competencia);
        Assert.Equal("12/2026", ArquivoBaseMensal.FormatarCompetenciaExibicao(competencia));
        Assert.True(ArquivoBaseMensal.EhArquivoMensalPadrao(nome));
        Assert.True(ArquivoBaseMensal.EhArquivoLegado("Simples.zip"));
    }

    [Fact]
    public void ArquivoBaseMensal_DevePriorizarMaisRecenteEPreservarLegadoNaLimpeza()
    {
        string antigo = Path.Combine(_tempDir, "Simples_10_2026.zip");
        string recente = Path.Combine(_tempDir, "Simples_12_2026.zip");
        string legado = Path.Combine(_tempDir, "Simples.zip");

        File.WriteAllText(antigo, "a");
        File.WriteAllText(recente, "b");
        File.WriteAllText(legado, "c");

        string? escolhido = ArquivoBaseMensal.LocalizarMaisRecenteNoDiretorio(_tempDir);
        Assert.Equal(recente, escolhido);

        int removidos = ArquivoBaseMensal.RemoverVersoesAnterioresNoDiretorio(_tempDir, recente);
        Assert.Equal(1, removidos);
        Assert.False(File.Exists(antigo));
        Assert.True(File.Exists(recente));
        Assert.True(File.Exists(legado));
    }

    [Fact]
    public void EstadoBaseSelecionada_DeveDistinguirMetadadoDeOutroArquivo()
    {
        string baseEscolhida = Path.Combine(_tempDir, "Simples_12_2026.zip");
        File.WriteAllText(baseEscolhida, "conteudo-novo");

        var registroOutroArquivo = new RegistroBaseReceitaLocal(
            Id: 1,
            Competencia: "2026-10",
            PastaOrigem: "2026-10",
            Fonte: FonteBaseReceita.ReceitaFederal,
            BaixadoEmUtc: DateTimeOffset.UtcNow.AddDays(-30),
            TamanhoBytes: 99999,
            CaminhoArquivo: Path.Combine(_tempDir, "Simples_10_2026.zip"),
            TotalRegistros: 50_000_000);

        EstadoBaseSelecionada estado = EstadoBaseSelecionada.Avaliar(baseEscolhida, registroOutroArquivo);

        Assert.True(estado.Disponivel);
        Assert.False(estado.MetadadoCorresponde);
        Assert.Equal("2026-12", estado.Competencia);
        Assert.Equal("12/2026", estado.CompetenciaExibicao);
        Assert.Null(estado.TotalRegistros);
    }

    [Fact]
    public void ConfiguracaoInstalacaoService_DeveGravarPastaEquipeEBaseMaisRecente()
    {
        string pastaEquipe = Path.Combine(_tempDir, "Equipe");
        string pastaBase = Path.Combine(pastaEquipe, TeamSyncService.PastaBaseMensal);
        Directory.CreateDirectory(pastaBase);
        string baseZip = Path.Combine(pastaBase, "Simples_12_2026.zip");
        File.WriteAllText(baseZip, "zip");

        string settingsPath = Path.Combine(_tempDir, "settings.json");
        ConfiguracaoInstalacaoService.AplicarConfiguracaoInicial(pastaEquipe, settingsPath);

        Assert.True(File.Exists(settingsPath));
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
        Assert.Equal(pastaEquipe, doc.RootElement.GetProperty("PastaCompartilhadaEquipe").GetString());
        Assert.True(doc.RootElement.GetProperty("ConfiguracaoInicialConcluida").GetBoolean());
        Assert.Equal(baseZip, doc.RootElement.GetProperty("CaminhoBaseSimples").GetString());
    }

    [Fact]
    public async Task TeamSyncService_NaoDeveSobrescreverCompetenciaCompartilhadaMaisRecente()
    {
        string dbPath = Path.Combine(_tempDir, "cache.db");
        var repo = new SqliteCacheRepository(dbPath);
        var sync = new TeamSyncService(repo, Path.Combine(_tempDir, "fila"));

        string pastaEquipe = Path.Combine(_tempDir, "EquipeSync");
        sync.InicializarEstruturaCompartilhada(pastaEquipe);

        string baseCompartilhadaRecente = Path.Combine(pastaEquipe, TeamSyncService.PastaBaseMensal, "Simples_12_2026.zip");
        CriarZipMinimo(baseCompartilhadaRecente);

        string baseLocalAntiga = Path.Combine(_tempDir, "Simples_10_2026.zip");
        CriarZipMinimo(baseLocalAntiga);

        string? resultado = await sync.PublicarBaseMensalCompartilhadaAsync(pastaEquipe, baseLocalAntiga, "2026-10");

        Assert.Equal(baseCompartilhadaRecente, resultado);
        Assert.True(File.Exists(baseCompartilhadaRecente));
        Assert.False(File.Exists(Path.Combine(pastaEquipe, TeamSyncService.PastaBaseMensal, "Simples_10_2026.zip")));
    }

    private static void CriarZipMinimo(string caminho)
    {
        using ZipArchive zip = ZipFile.Open(caminho, ZipArchiveMode.Create);
        ZipArchiveEntry entry = zip.CreateEntry("simples.csv");
        using var writer = new StreamWriter(entry.Open());
        writer.WriteLine("\"00000001\";\"S\";\"20200101\";\"00000000\";\"N\";\"00000000\";\"00000000\"");
    }
}
