using Simnac.Core.Data;

namespace Simnac.App.Services;

/// <summary>
/// Carrega em tempo de execução os scripts desacoplados do WebView2 (pasta scripts/).
/// Permite atualizar seletores do portal da Receita Federal sem recompilar o executável,
/// priorizando o arquivo calibrado no perfil local do usuário (%LOCALAPPDATA%\Simnac\scripts\selectors.json).
/// </summary>
public sealed class WebViewScriptLoader
{
    /// <summary>
    /// Cookie da Receita Federal que deve ser removido via CoreWebView2CookieManager entre consultas
    /// para evitar erro HTTP 431 (Request Header Fields Too Large) em lotes sequenciais.
    /// </summary>
    public const string CookieTempDataProviderName = ".AspNetCore.Mvc.CookieTempDataProvider";

    private readonly string _scriptsDirectory;
    private readonly string _userScriptsDirectory;

    public WebViewScriptLoader(string? baseDirectory = null)
    {
        string root = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;

        _scriptsDirectory = Path.Combine(root, "scripts");
        _userScriptsDirectory = Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "scripts");
    }

    public string ObterCaminhoScriptReceita() => Path.Combine(_scriptsDirectory, "receita_simples.js");

    public string ObterCaminhoSeletoresPadrao() => Path.Combine(_scriptsDirectory, "selectors.json");

    public string ObterCaminhoSeletoresUsuario() => Path.Combine(_userScriptsDirectory, "selectors.json");

    public bool PossuiSeletoresCalibradosUsuario => File.Exists(ObterCaminhoSeletoresUsuario());

    public string ObterCaminhoSeletores()
    {
        string usuario = ObterCaminhoSeletoresUsuario();
        return File.Exists(usuario) ? usuario : ObterCaminhoSeletoresPadrao();
    }

    public Task<string> LerScriptReceitaAsync(CancellationToken cancellationToken = default)
        => File.ReadAllTextAsync(ObterCaminhoScriptReceita(), cancellationToken);

    public Task<string> LerSeletoresJsonAsync(CancellationToken cancellationToken = default)
        => File.ReadAllTextAsync(ObterCaminhoSeletores(), cancellationToken);

    public Task<string> LerSeletoresPadraoJsonAsync(CancellationToken cancellationToken = default)
        => File.ReadAllTextAsync(ObterCaminhoSeletoresPadrao(), cancellationToken);

    public async Task SalvarSeletoresUsuarioAsync(string json, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_userScriptsDirectory);
        await File.WriteAllTextAsync(ObterCaminhoSeletoresUsuario(), json, cancellationToken);
    }

    public void RestaurarSeletoresPadrao()
    {
        string usuario = ObterCaminhoSeletoresUsuario();
        if (File.Exists(usuario))
        {
            File.Delete(usuario);
        }
    }
}
