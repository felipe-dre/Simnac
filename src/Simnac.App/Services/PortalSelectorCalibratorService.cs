using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Simnac.App.Services;

public sealed class ResultadoCalibracaoPortal
{
    public bool Sucesso { get; init; }
    public string Mensagem { get; init; } = string.Empty;
    public string SeletorCnpj { get; init; } = string.Empty;
    public string SeletorBotaoConsultar { get; init; } = string.Empty;
    public string SeletorPainelResultado { get; init; } = string.Empty;
    public int TotalSeletoresCaptcha { get; init; }
}

/// <summary>
/// Acessa silenciosamente o portal oficial da Receita Federal via WebView2 oculto,
/// inspeciona o DOM real da página de Consulta Optantes e atualiza os seletores CSS
/// em %LOCALAPPDATA%\Simnac\scripts\selectors.json para manter o motor funcional
/// caso a Receita altere IDs, classes ou estrutura HTML.
/// </summary>
public sealed class PortalSelectorCalibratorService
{
    private const string UrlPortalOficial = "https://consopt.www8.receita.fazenda.gov.br/consultaoptantes";

    private static readonly string ScriptInspecaoDom = """
        (() => {
            function cssEscapeSafe(v) {
                if (typeof CSS !== 'undefined' && CSS.escape) return CSS.escape(v);
                return String(v).replace(/([ #;?%&,.+*~':"!^$[\]()=>|\/@])/g, '\\$1');
            }

            function buildSelector(el) {
                if (!el) return '';
                if (el.id) return '#' + cssEscapeSafe(el.id);
                const tag = el.tagName.toLowerCase();
                const name = el.getAttribute('name');
                if (name) return `${tag}[name='${name}']`;
                const cls = Array.from(el.classList || []).filter(c => c && !c.startsWith('ng-') && c.length < 32);
                if (cls.length > 0) return `${tag}.${cls.slice(0, 2).map(cssEscapeSafe).join('.')}`;
                const type = el.getAttribute('type');
                if (type) return `${tag}[type='${type}']`;
                return tag;
            }

            // 1. Localiza campo de CNPJ por id/name/placeholder/aria-label/label associado ou maxlength
            const inputs = Array.from(document.querySelectorAll('input')).filter(i => {
                const t = (i.type || 'text').toLowerCase();
                return t !== 'hidden' && t !== 'submit' && t !== 'button' && t !== 'checkbox' && t !== 'radio';
            });

            let cnpjEl = inputs.find(i => /cnpj/i.test(`${i.id} ${i.name} ${i.placeholder} ${i.getAttribute('aria-label') || ''}`));
            if (!cnpjEl) {
                const label = Array.from(document.querySelectorAll('label')).find(l => /cnpj/i.test(l.innerText || ''));
                if (label && label.htmlFor) cnpjEl = document.getElementById(label.htmlFor);
            }
            if (!cnpjEl) {
                cnpjEl = inputs.find(i => i.maxLength === 14 || i.maxLength === 18) || inputs[0] || null;
            }

            // 2. Localiza botão Consultar dentro do mesmo formulário (ou na página)
            const form = cnpjEl ? cnpjEl.closest('form') : document.querySelector('form');
            const scope = form || document;
            const buttons = Array.from(scope.querySelectorAll("button, input[type='submit'], input[type='button'], a.btn"));
            let submitEl = buttons.find(b => /consultar|pesquisar|buscar/i.test((b.innerText || b.value || '').trim()));
            if (!submitEl) {
                submitEl = buttons.find(b => (b.type || '').toLowerCase() === 'submit') || buttons[0] || null;
            }

            let submitSelector = buildSelector(submitEl);
            if (form && form.id && submitEl && !submitEl.id) {
                submitSelector = `#${cssEscapeSafe(form.id)} ${submitSelector}`;
            }

            // 3. Detecta possíveis containers de captcha presentes na página
            const captchaSelectors = [];
            document.querySelectorAll("iframe[src*='hcaptcha'], iframe[src*='recaptcha'], .h-captcha, .g-recaptcha, [data-sitekey]").forEach(el => {
                const tag = el.tagName.toLowerCase();
                if (tag === 'iframe') {
                    const src = el.getAttribute('src') || '';
                    if (/hcaptcha/i.test(src)) captchaSelectors.push("iframe[src*='hcaptcha.com'][src*='challenge']");
                    else if (/recaptcha/i.test(src)) captchaSelectors.push("iframe[src*='recaptcha']");
                }
            });

            // 4. Detecta container principal de conteúdo/resultado
            const resultEl = document.querySelector('#conteudo, main, .panel-body, .card-body');
            const resultSelector = resultEl ? buildSelector(resultEl) : '#conteudo';

            return {
                url: window.location.href,
                title: document.title || '',
                cnpjSelector: buildSelector(cnpjEl),
                submitSelector: submitSelector,
                resultSelector: resultSelector,
                captchaSelectors: Array.from(new Set(captchaSelectors)),
                foundCnpj: !!cnpjEl,
                foundSubmit: !!submitEl
            };
        })();
        """;

    private readonly WebViewScriptLoader _scriptLoader;

    public PortalSelectorCalibratorService(WebViewScriptLoader scriptLoader)
    {
        _scriptLoader = scriptLoader;
    }

    public async Task<ResultadoCalibracaoPortal> CalibrarSilenciosamenteAsync(
        WebView2 hiddenWebView,
        CancellationToken cancellationToken = default)
    {
        await hiddenWebView.EnsureCoreWebView2Async();
        CoreWebView2 core = hiddenWebView.CoreWebView2;

        // Restringe navegação do calibrador ao domínio oficial da Receita Federal.
        var navTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            navTcs.TrySetResult(args.IsSuccess);
        }

        core.NavigationCompleted += OnNavigationCompleted;
        try
        {
            using CancellationTokenRegistration reg = cancellationToken.Register(() => navTcs.TrySetCanceled());
            core.Navigate(UrlPortalOficial);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));
            using CancellationTokenRegistration timeoutReg = timeoutCts.Token.Register(() => navTcs.TrySetResult(false));

            bool carregou = await navTcs.Task;
            if (!carregou)
            {
                return new ResultadoCalibracaoPortal
                {
                    Sucesso = false,
                    Mensagem = "Não foi possível carregar o portal da Receita Federal em segundo plano (verifique sua conexão ou tente novamente)."
                };
            }

            // Aguarda renderização inicial do formulário da Receita.
            await Task.Delay(1200, cancellationToken);

            string rawJson = await core.ExecuteScriptAsync(ScriptInspecaoDom);
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            JsonElement root = doc.RootElement;

            bool foundCnpj = root.TryGetProperty("foundCnpj", out JsonElement fCnpj) && fCnpj.GetBoolean();
            bool foundSubmit = root.TryGetProperty("foundSubmit", out JsonElement fSub) && fSub.GetBoolean();

            if (!foundCnpj || !foundSubmit)
            {
                return new ResultadoCalibracaoPortal
                {
                    Sucesso = false,
                    Mensagem = "O portal respondeu, mas o formulário de CNPJ não foi localizado (pode estar temporariamente indisponível ou em manutenção)."
                };
            }

            string cnpjSel = root.GetProperty("cnpjSelector").GetString() ?? "#Cnpj";
            string submitSel = root.GetProperty("submitSelector").GetString() ?? "#consultarForm button.btn-verde";
            string resultSel = root.GetProperty("resultSelector").GetString() ?? "#conteudo";

            // Carrega o selectors.json atual (ou padrão) como base e mescla os novos seletores no topo de prioridade.
            string baseJson = await _scriptLoader.LerSeletoresPadraoJsonAsync(cancellationToken);
            JsonObject? config = JsonNode.Parse(baseJson)?.AsObject();
            if (config is null)
            {
                return new ResultadoCalibracaoPortal
                {
                    Sucesso = false,
                    Mensagem = "Falha ao ler a estrutura base de seletores."
                };
            }

            config["updatedAt"] = DateTime.Now.ToString("yyyy-MM-dd");
            config["author"] = "Felipe S";
            config["portalUrl"] = UrlPortalOficial;

            JsonObject selectors = config["selectors"]?.AsObject() ?? new JsonObject();
            config["selectors"] = selectors;

            string cnpjCombinado = PrependSelector(cnpjSel, selectors["cnpjInput"]?.GetValue<string>());
            string submitCombinado = PrependSelector(submitSel, selectors["submitButton"]?.GetValue<string>());
            string resultCombinado = PrependSelector(resultSel, selectors["resultPanel"]?.GetValue<string>());

            selectors["cnpjInput"] = cnpjCombinado;
            selectors["submitButton"] = submitCombinado;
            selectors["resultPanel"] = resultCombinado;

            JsonArray captchaArray = selectors["captchaContainers"]?.AsArray() ?? new JsonArray();
            var captchasExistentes = new HashSet<string>(
                captchaArray.Select(n => n?.GetValue<string>() ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)),
                StringComparer.OrdinalIgnoreCase);

            if (root.TryGetProperty("captchaSelectors", out JsonElement capElem) && capElem.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in capElem.EnumerateArray())
                {
                    string? sel = item.GetString();
                    if (!string.IsNullOrWhiteSpace(sel) && captchasExistentes.Add(sel))
                    {
                        captchaArray.Add(sel);
                    }
                }
            }

            selectors["captchaContainers"] = captchaArray;

            string jsonFinal = config.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            await _scriptLoader.SalvarSeletoresUsuarioAsync(jsonFinal, cancellationToken);

            // Navega para about:blank para liberar memória do WebView oculto.
            core.Navigate("about:blank");

            return new ResultadoCalibracaoPortal
            {
                Sucesso = true,
                Mensagem = $"Campos do portal atualizados com sucesso em {DateTime.Now:dd/MM/yyyy HH:mm}.",
                SeletorCnpj = cnpjSel,
                SeletorBotaoConsultar = submitSel,
                SeletorPainelResultado = resultSel,
                TotalSeletoresCaptcha = captchaArray.Count
            };
        }
        finally
        {
            core.NavigationCompleted -= OnNavigationCompleted;
        }
    }

    private static string PrependSelector(string novo, string? existentes)
    {
        var lista = new List<string>();
        if (!string.IsNullOrWhiteSpace(novo))
        {
            lista.Add(novo.Trim());
        }

        if (!string.IsNullOrWhiteSpace(existentes))
        {
            foreach (string parte in existentes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!lista.Contains(parte, StringComparer.OrdinalIgnoreCase))
                {
                    lista.Add(parte);
                }
            }
        }

        return string.Join(", ", lista);
    }
}
