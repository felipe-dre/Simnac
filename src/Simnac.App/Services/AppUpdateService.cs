using System.Reflection;
using Velopack;
using Velopack.Sources;

namespace Simnac.App.Services;

public sealed record ResultadoVerificacaoAppUpdate(
    bool Disponivel,
    string? NovaVersao,
    string Mensagem,
    UpdateInfo? Info);

/// <summary>
/// Gerencia verificações e aplicação de atualizações automáticas do Simnac via Velopack.
/// Suporta tanto GitHub Releases quanto pasta compartilhada na rede corporativa (\\servidor\...).
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class AppUpdateService
{
    public const string UrlPadraoGitHub = "https://github.com/felipe-dre/Simnac";

    public string ObterVersaoAtualTexto()
    {
        try
        {
            UpdateManager mgr = CriarManager(AppServices.Settings.Atual.OrigemAtualizacaoApp);
            if (mgr.IsInstalled && mgr.CurrentVersion is not null)
            {
                return $"v{mgr.CurrentVersion}";
            }
        }
        catch
        {
            // Fallback para versão do assembly quando executado fora do instalador Velopack (dev/portátil).
        }

        Version? asmVer = Assembly.GetExecutingAssembly().GetName().Version;
        string versao = asmVer is not null ? $"{asmVer.Major}.{asmVer.Minor}.{Math.Max(0, asmVer.Build)}" : "1.0.0";
        return $"v{versao} (modo portátil/dev)";
    }

    public bool EstaInstaladoComVelopack()
    {
        try
        {
            UpdateManager mgr = CriarManager(AppServices.Settings.Atual.OrigemAtualizacaoApp);
            return mgr.IsInstalled;
        }
        catch
        {
            return false;
        }
    }

    public async Task<ResultadoVerificacaoAppUpdate> VerificarAtualizacaoAsync(string? origemCustomizada = null)
    {
        string origem = string.IsNullOrWhiteSpace(origemCustomizada)
            ? AppServices.Settings.Atual.OrigemAtualizacaoApp
            : origemCustomizada.Trim();

        if (string.IsNullOrWhiteSpace(origem))
        {
            origem = UrlPadraoGitHub;
        }

        UpdateManager mgr = CriarManager(origem);
        if (!mgr.IsInstalled)
        {
            return new ResultadoVerificacaoAppUpdate(
                Disponivel: false,
                NovaVersao: null,
                Mensagem: "Executando em modo portátil/desenvolvimento. Instale usando Simnac-win-Setup.exe para ativar atualizações automáticas.",
                Info: null);
        }

        UpdateInfo? info = await mgr.CheckForUpdatesAsync();
        if (info is null)
        {
            return new ResultadoVerificacaoAppUpdate(
                Disponivel: false,
                NovaVersao: null,
                Mensagem: $"O Simnac já está na versão mais recente (v{mgr.CurrentVersion}).",
                Info: null);
        }

        string nova = $"v{info.TargetFullRelease.Version}";
        return new ResultadoVerificacaoAppUpdate(
            Disponivel: true,
            NovaVersao: nova,
            Mensagem: $"Nova versão disponível: {nova}. Clique em 'Baixar e Atualizar Agora'.",
            Info: info);
    }

    public async Task BaixarEAplicarAsync(
        UpdateInfo info,
        string? origemCustomizada = null,
        Action<int>? progressoPercentual = null)
    {
        string origem = string.IsNullOrWhiteSpace(origemCustomizada)
            ? AppServices.Settings.Atual.OrigemAtualizacaoApp
            : origemCustomizada.Trim();

        UpdateManager mgr = CriarManager(string.IsNullOrWhiteSpace(origem) ? UrlPadraoGitHub : origem);
        await mgr.DownloadUpdatesAsync(info, progress => progressoPercentual?.Invoke(progress));
        mgr.ApplyUpdatesAndRestart(info);
    }

    private static UpdateManager CriarManager(string origem)
    {
        string limpa = origem.Trim();

        if (limpa.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
        {
            return new UpdateManager(new GithubSource(limpa, accessToken: null, prerelease: false));
        }

        if (limpa.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            limpa.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return new UpdateManager(limpa);
        }

        // Caminho local ou pasta compartilhada na rede interna da empresa (ex.: \\servidor\fiscal\Simnac\updates).
        return new UpdateManager(new SimpleFileSource(new DirectoryInfo(limpa)));
    }
}
