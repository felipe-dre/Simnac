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
     * Detecta se há desafio visual hCaptcha aberto na tela para acionar o Modo Copiloto.
     * Ignora iframes ocultos/0x0 do hCaptcha invisível e o próprio botão Consultar (.h-captcha).
     */
    function detectCaptcha(config) {
        const selectors = (config && config.selectors && config.selectors.captchaContainers) || [];
        const doc = getTargetDocument(config && config.selectors);

        for (const selector of selectors) {
            const elements = Array.from(doc.querySelectorAll(selector));
            if (doc !== document) {
                elements.push(...Array.from(document.querySelectorAll(selector)));
            }

            for (const element of elements) {
                const style = window.getComputedStyle(element);
                const parentStyle = element.parentElement ? window.getComputedStyle(element.parentElement) : null;
                const rect = element.getBoundingClientRect();

                const visivel = style
                    && style.display !== "none"
                    && style.visibility !== "hidden"
                    && style.opacity !== "0"
                    && (!parentStyle || (parentStyle.visibility !== "hidden" && parentStyle.display !== "none" && parentStyle.opacity !== "0"))
                    && rect.width > 120
                    && rect.height > 120;

                if (visivel) {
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
     * Clica automaticamente no botão "+ Mais informações" na página de resultado da Receita
     * para revelar os blocos de Períodos Anteriores, Eventos Futuros e MEI TAC antes da extração.
     */
    function expandMoreInfo(config) {
        const doc = getTargetDocument(config && config.selectors);
        const bodyText = ((doc && doc.body && doc.body.innerText) || "").toLowerCase();

        // Evita fechar o painel se os blocos extras já estiverem visíveis.
        if (bodyText.includes("eventos futuros") && bodyText.includes("períodos anteriores")) {
            return { clicked: false, alreadyExpanded: true };
        }

        const customSelector = config && config.selectors && config.selectors.maisInformacoesButton;
        let botao = customSelector ? doc.querySelector(customSelector) : null;

        if (!botao) {
            const candidatos = Array.from(doc.querySelectorAll("button, a, input[type='button'], input[type='submit']"));
            botao = candidatos.find(el => {
                const txt = ((el.innerText || el.value || "")).toLowerCase();
                return txt.includes("mais informa");
            }) || null;
        }

        if (!botao) {
            return { clicked: false, alreadyExpanded: false };
        }

        botao.click();
        return { clicked: true, alreadyExpanded: false };
    }

    /**
     * Verifica se os blocos de "+ Mais informações" já estão renderizados no DOM.
     */
    function hasMoreInfoLoaded(config) {
        const doc = getTargetDocument(config && config.selectors);
        const bodyText = ((doc && doc.body && doc.body.innerText) || "").toLowerCase();
        return {
            loaded: bodyText.includes("eventos futuros") || bodyText.includes("períodos anteriores")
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
        version: "1.2.0",
        detectCaptcha: detectCaptcha,
        fillCnpj: fillCnpj,
        submitConsulta: submitConsulta,
        hasResultLoaded: hasResultLoaded,
        expandMoreInfo: expandMoreInfo,
        hasMoreInfoLoaded: hasMoreInfoLoaded,
        extractResult: extractResult
    };
})();
