/**
 * Simnac — Script externo de interação com o Portal do Simples Nacional (Receita Federal)
 * Autor: [Felipe S]
 * Data: 2026-12-13
 *
 * Motivação arquitetural:
 * Mantido fora do binário C# compilado para permitir ajustes imediatos nos seletores DOM
 * caso a Receita Federal altere o HTML da página de Consulta Optantes sem exigir rebuild.
 */

window.SimnacReceita = (function () {
    "use strict";

    /**
     * Resolve o documento alvo (documento principal ou iframe interno de consulta da Receita,
     * quando acessível sob a mesma origem).
     */
    function getTargetDocument(selectors) {
        if (selectors && selectors.iframeConsulta) {
            const iframe = document.querySelector(selectors.iframeConsulta);
            if (iframe) {
                try {
                    if (iframe.contentDocument) {
                        return iframe.contentDocument;
                    }
                } catch (_crossOriginError) {
                    // Quando o iframe estiver em subdomínio distinto, o motor WebView2 atua sobre o frame carregado.
                }
            }
        }
        return document;
    }

    /**
     * Detecta se há desafio hCaptcha ou validação humana ativa na página para acionar o Modo Copiloto.
     */
    function detectCaptcha(config) {
        const selectors = (config && config.selectors && config.selectors.captchaContainers) || [];
        const doc = getTargetDocument(config && config.selectors);

        for (const selector of selectors) {
            const element = doc.querySelector(selector) || document.querySelector(selector);
            if (element) {
                const style = window.getComputedStyle(element);
                if (style && style.display !== "none" && style.visibility !== "hidden") {
                    return { captchaDetected: true, matchedSelector: selector };
                }
            }
        }

        return { captchaDetected: false, matchedSelector: null };
    }

    /**
     * Preenche o campo de CNPJ tratando-o sempre como string (preservando zeros à esquerda
     * e compatibilidade futura com CNPJ alfanumérico) e dispara eventos nativos do DOM.
     */
    function fillCnpj(cnpjString, config) {
        const doc = getTargetDocument(config && config.selectors);
        const inputSelector = config && config.selectors && config.selectors.cnpjInput;
        if (!inputSelector) {
            return { success: false, reason: "Seletor de campo CNPJ não configurado." };
        }

        const input = doc.querySelector(inputSelector);
        if (!input) {
            return { success: false, reason: "Campo de CNPJ não encontrado no DOM atual." };
        }

        const nativeSetter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, "value")?.set;
        if (nativeSetter) {
            nativeSetter.call(input, String(cnpjString));
        } else {
            input.value = String(cnpjString);
        }

        input.focus();
        input.dispatchEvent(new Event("input", { bubbles: true }));
        input.dispatchEvent(new Event("change", { bubbles: true }));

        return { success: true };
    }

    /**
     * Aciona o botão de submissão do formulário de Consulta Optantes.
     */
    function submitConsulta(config) {
        const doc = getTargetDocument(config && config.selectors);
        const buttonSelector = config && config.selectors && config.selectors.submitButton;
        if (!buttonSelector) {
            return { success: false, reason: "Seletor de botão de envio não configurado." };
        }

        const button = doc.querySelector(buttonSelector);
        if (!button) {
            return { success: false, reason: "Botão de consulta não encontrado no DOM atual." };
        }

        button.click();
        return { success: true };
    }

    /**
     * Verifica se o texto da página já contém marcadores conhecidos de resultado da Consulta Optantes.
     */
    function hasResultLoaded(config) {
        const extracted = extractResult(config);
        const textUpper = (extracted.rawText || "").toUpperCase();
        const markers = config && config.textMarkers;

        const allMarkers = [
            ...((markers && markers.simplesOptante) || []),
            ...((markers && markers.simplesNaoOptante) || [])
        ];

        const matched = allMarkers.some(m => textUpper.includes(String(m).toUpperCase()));
        return {
            loaded: matched || extracted.hasError,
            hasError: extracted.hasError
        };
    }

    /**
     * Extrai o texto bruto do painel de resultado para classificação detalhada na camada C#.
     */
    function extractResult(config) {
        const doc = getTargetDocument(config && config.selectors);
        const resultSelector = (config && config.selectors && config.selectors.resultPanel) || "body";
        const errorSelector = config && config.selectors && config.selectors.errorAlert;

        const errorElement = errorSelector ? doc.querySelector(errorSelector) : null;
        const resultElement = doc.querySelector(resultSelector) || doc.body;
        const rawText = resultElement ? (resultElement.innerText || "").trim() : "";

        return {
            hasError: Boolean(errorElement && (errorElement.innerText || "").trim().length > 0),
            errorMessage: errorElement ? (errorElement.innerText || "").trim() : null,
            rawText: rawText,
            extractedAtUtc: new Date().toISOString()
        };
    }

    return {
        version: "1.1.0",
        detectCaptcha: detectCaptcha,
        fillCnpj: fillCnpj,
        submitConsulta: submitConsulta,
        hasResultLoaded: hasResultLoaded,
        extractResult: extractResult
    };
})();
