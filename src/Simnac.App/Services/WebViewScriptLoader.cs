namespace Simnac.App.Services;

/// <summary>
/// Carrega em tempo de execução os scripts desacoplados do WebView2 (pasta scripts/).
/// Permite atualizar seletores do portal da Receita Federal sem recompilar o executável.
/// </summary>
public sealed class WebViewScriptLoader
{
    /// <summary>
    /// Cookie da Receita Federal que deve ser removido via CoreWebView2CookieManager entre consultas
    /// para evitar erro HTTP 431 (Request Header Fields Too Large) em lotes sequenciais.
    /// </summary>
    public const string CookieTempDataProviderName = ".AspNetCore.Mvc.CookieTempDataProvider";

    private readonly string _scriptsDirectory;

    public WebViewScriptLoader(string? baseDirectory = null)
    {
        string root = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;

        _scriptsDirectory = Path.Combine(root, "scripts");
    }

    public string ObterCaminhoScriptReceita() => Path.Combine(_scriptsDirectory, "receita_simples.js");

    public string ObterCaminhoSeletores() => Path.Combine(_scriptsDirectory, "selectors.json");

    public Task<string> LerScriptReceitaAsync(CancellationToken cancellationToken = default)
        => File.ReadAllTextAsync(ObterCaminhoScriptReceita(), cancellationToken);

    public Task<string> LerSeletoresJsonAsync(CancellationToken cancellationToken = default)
        => File.ReadAllTextAsync(ObterCaminhoSeletores(), cancellationToken);
}
