using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Tests;

/// <summary>
/// Testes unitários da descoberta automática, fallback, streaming, controle de versão SQLite
/// e cancelamento seguro da base pública Simples.zip.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class BaseReceitaUpdaterServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"simnac-updater-{Guid.NewGuid():N}");

    public BaseReceitaUpdaterServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ExtrairPastaMaisRecenteReceita_DeveEscolherCompetenciaMaisRecenteEIgnorarInvalidas()
    {
        const string html = """
            <html><body>
              <a href="../">Parent Directory</a>
              <a href="2025-11/">2025-11/</a>
              <a href="2026-02/">2026-02/</a>
              <a href="2026-13/">2026-13/</a>
              <a href="./2026-11/">2026-11/</a>
              <a href="2026-09/">2026-09/</a>
            </body></html>
            """;

        string? resultado = BaseReceitaUpdaterService.ExtrairPastaMaisRecenteReceita(html);

        Assert.Equal("2026-11", resultado);
    }

    [Fact]
    public void ExtrairPastaMaisRecenteCasaDosDados_DeveEscolherDataMaisRecente()
    {
        const string html = """
            <html><body>
              <a href="2026-08-10/">2026-08-10/</a>
              <a href="2026-11-15/">2026-11-15/</a>
              <a href="2026-11-01/">2026-11-01/</a>
              <a href="2026-02-30/">2026-02-30/</a>
            </body></html>
            """;

        string? resultado = BaseReceitaUpdaterService.ExtrairPastaMaisRecenteCasaDosDados(html);

        Assert.Equal("2026-11-15", resultado);
    }

    [Fact]
    public async Task DescobrirUltimaVersao_DeveAcionarFallbackParaCasaDosDadosQuandoReceitaRetornarErro()
    {
        var repo = CriarRepositorio();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string url = req.RequestUri!.ToString();
            if (url.StartsWith(BaseReceitaUpdaterService.UrlIndiceReceitaFederal, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            if (url.StartsWith(BaseReceitaUpdaterService.UrlIndiceCasaDosDados, StringComparison.OrdinalIgnoreCase))
            {
                const string htmlMirror = """
                    <html><body>
                      <a href="2026-10-12/">2026-10-12/</a>
                      <a href="2026-11-14/">2026-11-14/</a>
                    </body></html>
                    """;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(htmlMirror, Encoding.UTF8, "text/html")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        var service = new BaseReceitaUpdaterService(
            repo,
            http,
            Path.Combine(_tempDir, "Simples.zip"),
            maxTentativasPorFonte: 1,
            timeoutDescoberta: TimeSpan.FromSeconds(5),
            intervaloRetentativa: TimeSpan.Zero);

        BaseReceitaDisponivel encontrada = await service.DescobrirUltimaVersaoDisponivelAsync();

        Assert.Equal(FonteBaseReceita.MirrorCasaDosDados, encontrada.Fonte);
        Assert.Equal("2026-11", encontrada.Competencia);
        Assert.Equal("2026-11-14", encontrada.PastaOrigem);
        Assert.Equal($"{BaseReceitaUpdaterService.UrlIndiceCasaDosDados}2026-11-14/Simples.zip", encontrada.UrlDownload);
    }

    [Fact]
    public async Task VerificarEBaixarAsync_DeveBloquearDownloadRedundanteEPermitirForcarAtualizacao()
    {
        var repo = CriarRepositorio();
        byte[] zipBytes = CriarZipSimplesValidoEmMemoria();
        int downloadsExecutados = 0;

        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string url = req.RequestUri!.ToString();
            if (url == BaseReceitaUpdaterService.UrlIndiceReceitaFederal)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<a href=\"2026-11/\">2026-11/</a>", Encoding.UTF8, "text/html")
                });
            }

            if (url == $"{BaseReceitaUpdaterService.UrlIndiceReceitaFederal}2026-11/Simples.zip")
            {
                downloadsExecutados++;
                var content = new ByteArrayContent(zipBytes);
                content.Headers.ContentLength = zipBytes.Length;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        string destinoZip = Path.Combine(_tempDir, "Simples.zip");
        using var http = new HttpClient(handler);
        var service = new BaseReceitaUpdaterService(
            repo,
            http,
            destinoZip,
            maxTentativasPorFonte: 1,
            intervaloRetentativa: TimeSpan.Zero);

        // 1ª chamada: baixa normalmente e grava versão no SQLite.
        ResultadoAtualizacaoBase primeira = await service.VerificarEBaixarAsync();
        Assert.True(primeira.DownloadRealizado);
        Assert.False(primeira.JaEstavaAtualizada);
        Assert.Equal("2026-11", primeira.RegistroLocal.Competencia);
        Assert.Equal(FonteBaseReceita.ReceitaFederal, primeira.RegistroLocal.Fonte);
        Assert.Equal(Path.Combine(_tempDir, "Simples_11_2026.zip"), primeira.RegistroLocal.CaminhoArquivo);
        Assert.True(File.Exists(primeira.RegistroLocal.CaminhoArquivo));
        Assert.False(File.Exists($"{primeira.RegistroLocal.CaminhoArquivo}.part"));
        Assert.Equal(1, downloadsExecutados);

        // 2ª chamada: competência já está no SQLite e arquivo íntegro → pula download.
        ResultadoAtualizacaoBase segunda = await service.VerificarEBaixarAsync(forcarAtualizacao: false);
        Assert.False(segunda.DownloadRealizado);
        Assert.True(segunda.JaEstavaAtualizada);
        Assert.Equal(1, downloadsExecutados);

        // 3ª chamada: usuário força atualização → baixa novamente.
        ResultadoAtualizacaoBase forcada = await service.VerificarEBaixarAsync(forcarAtualizacao: true);
        Assert.True(forcada.DownloadRealizado);
        Assert.Equal(2, downloadsExecutados);
    }

    [Fact]
    public async Task VerificarEBaixarAsync_DeveDescartarPartEPreservarZipAnteriorAoCancelar()
    {
        var repo = CriarRepositorio();
        string destinoZip = Path.Combine(_tempDir, "Simples.zip");
        byte[] zipAnterior = CriarZipSimplesValidoEmMemoria();
        await File.WriteAllBytesAsync(destinoZip, zipAnterior);

        using var cts = new CancellationTokenSource();

        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            string url = req.RequestUri!.ToString();
            if (url == BaseReceitaUpdaterService.UrlIndiceReceitaFederal)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<a href=\"2026-12/\">2026-12/</a>", Encoding.UTF8, "text/html")
                });
            }

            if (url == $"{BaseReceitaUpdaterService.UrlIndiceReceitaFederal}2026-12/Simples.zip")
            {
                var stream = new CancelandoAposPrimeiroBlocoStream(cts);
                var content = new StreamContent(stream);
                content.Headers.ContentLength = 10_000_000;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        var service = new BaseReceitaUpdaterService(
            repo,
            http,
            destinoZip,
            maxTentativasPorFonte: 1,
            intervaloRetentativa: TimeSpan.Zero);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.VerificarEBaixarAsync(forcarAtualizacao: true, cancellationToken: cts.Token));

        // O arquivo parcial .part deve ser descartado e o Simples.zip anterior permanece intacto.
        Assert.False(File.Exists($"{destinoZip}.part"));
        Assert.True(File.Exists(destinoZip));
        Assert.Equal(zipAnterior.Length, new FileInfo(destinoZip).Length);
    }

    private SqliteCacheRepository CriarRepositorio()
    {
        return new SqliteCacheRepository(Path.Combine(_tempDir, "simnac_updater_test.db"));
    }

    private static byte[] CriarZipSimplesValidoEmMemoria()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("F.K03200$W.SIMPLES.CSV.D61114");
            using var writer = new StreamWriter(entry.Open(), Encoding.Latin1);
            writer.Write("\"00000011\";\"S\";\"20200101\";\"00000000\";\"N\";\"00000000\";\"00000000\"\n");
        }

        return ms.ToArray();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return _responder(request, cancellationToken);
        }
    }

    private sealed class CancelandoAposPrimeiroBlocoStream : Stream
    {
        private readonly CancellationTokenSource _cts;
        private bool _primeiroBlocoEnviado;

        public CancelandoAposPrimeiroBlocoStream(CancellationTokenSource cts) => _cts = cts;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 10_000_000;
        public override long Position { get; set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_primeiroBlocoEnviado)
            {
                _primeiroBlocoEnviado = true;
                int tamanho = Math.Min(buffer.Length, 4096);
                buffer.Span[..tamanho].Fill(0x41);
                _cts.Cancel();
                return ValueTask.FromResult(tamanho);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(0);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
