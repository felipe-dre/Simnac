using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Interpreta o texto extraído da página de Consulta Optantes da Receita Federal
/// (incluindo os blocos expandidos pelo botão "+ Mais informações") para classificar
/// Simples Nacional, SIMEI, Regime Regular de IBS/CBS, Períodos Anteriores e Eventos Futuros.
///
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed partial class ResultadoReceitaParser : IResultadoReceitaParser
{
    public ResultadoConsultaPortal Interpretar(
        string cnpjCompleto,
        string textoBrutoPagina,
        DateTimeOffset? referenciaUtc = null)
    {
        DateTimeOffset dataConsulta = referenciaUtc ?? DateTimeOffset.UtcNow;
        string cnpj = CnpjNormalizer.Normalizar(cnpjCompleto);
        string original = textoBrutoPagina ?? string.Empty;
        string textoNormalizado = RemoverAcentos(original).ToUpperInvariant();

        string? razaoSocial = ExtrairRazaoSocial(original);
        DetalhesConsultaPortal detalhes = ExtrairDetalhes(original);

        StatusSimplesNacional statusSimples = ClassificarSimples(textoNormalizado, detalhes);
        StatusRegimeIbsCbs statusIbsCbs = ClassificarIbsCbs(textoNormalizado, statusSimples, detalhes);

        return new ResultadoConsultaPortal(
            CnpjCompleto: cnpj,
            StatusSimples: statusSimples,
            StatusIbsCbs: statusIbsCbs,
            RazaoSocialDetectada: razaoSocial,
            Observacao: string.IsNullOrWhiteSpace(textoNormalizado) ? "Página retornou conteúdo vazio." : null,
            ConsultadoEmUtc: dataConsulta,
            Detalhes: detalhes.PossuiAlgumDado ? detalhes : null);
    }

    private static StatusSimplesNacional ClassificarSimples(string textoNormalizado, DetalhesConsultaPortal detalhes)
    {
        if (string.IsNullOrWhiteSpace(textoNormalizado))
        {
            return StatusSimplesNacional.Desconhecido;
        }

        string simeiNorm = RemoverAcentos(detalhes.SituacaoSimeiTexto ?? string.Empty).ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(simeiNorm))
        {
            if (simeiNorm.Contains("ENQUADRADO") && !simeiNorm.Contains("NAO ENQUADRADO"))
            {
                return StatusSimplesNacional.Mei;
            }
        }
        else if (textoNormalizado.Contains("ENQUADRADO NO SIMEI") && !textoNormalizado.Contains("NAO ENQUADRADO NO SIMEI"))
        {
            return StatusSimplesNacional.Mei;
        }

        string simplesNorm = RemoverAcentos(detalhes.SituacaoSimplesTexto ?? string.Empty).ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(simplesNorm))
        {
            if (simplesNorm.Contains("NAO OPTANTE"))
            {
                return StatusSimplesNacional.NaoOptante;
            }

            if (simplesNorm.Contains("OPTANTE"))
            {
                return StatusSimplesNacional.OptanteSimples;
            }
        }

        if (textoNormalizado.Contains("NAO OPTANTE PELO SIMPLES NACIONAL"))
        {
            return StatusSimplesNacional.NaoOptante;
        }

        if (textoNormalizado.Contains("OPTANTE PELO SIMPLES NACIONAL"))
        {
            return StatusSimplesNacional.OptanteSimples;
        }

        return StatusSimplesNacional.Desconhecido;
    }

    private static StatusRegimeIbsCbs ClassificarIbsCbs(
        string textoNormalizado,
        StatusSimplesNacional statusSimples,
        DetalhesConsultaPortal detalhes)
    {
        if (statusSimples is StatusSimplesNacional.NaoOptante or StatusSimplesNacional.Mei)
        {
            return StatusRegimeIbsCbs.NaoAplicavel;
        }

        // Prioriza a leitura exata das linhas oficiais:
        // "Situação no Regime Regular do IBS: ..." e "Situação no Regime Regular da CBS: ..."
        bool possuiLinhaIbsOuCbs = !string.IsNullOrWhiteSpace(detalhes.SituacaoIbsTexto)
            || !string.IsNullOrWhiteSpace(detalhes.SituacaoCbsTexto);

        if (possuiLinhaIbsOuCbs)
        {
            bool optanteIbs = TextoIndicaOptante(detalhes.SituacaoIbsTexto);
            bool optanteCbs = TextoIndicaOptante(detalhes.SituacaoCbsTexto);

            if (optanteIbs || optanteCbs)
            {
                return StatusRegimeIbsCbs.RegimeRegular;
            }

            return statusSimples == StatusSimplesNacional.OptanteSimples
                ? StatusRegimeIbsCbs.RecolhimentoNoSimples
                : StatusRegimeIbsCbs.NaoVerificado;
        }

        // Fallback para formatos textuais resumidos (ex.: linha única "Opção IBS/CBS: ...")
        bool mencionaIbsCbs = textoNormalizado.Contains("IBS") || textoNormalizado.Contains("CBS");
        if (mencionaIbsCbs)
        {
            if (textoNormalizado.Contains("NAO OPTANTE PELO REGIME REGULAR") ||
                textoNormalizado.Contains("NAO OPTOU PELO REGIME REGULAR") ||
                textoNormalizado.Contains("RECOLHIMENTO PELO SIMPLES"))
            {
                return StatusRegimeIbsCbs.RecolhimentoNoSimples;
            }

            if (textoNormalizado.Contains("OPTANTE PELO REGIME REGULAR"))
            {
                return StatusRegimeIbsCbs.RegimeRegular;
            }
        }

        return statusSimples == StatusSimplesNacional.OptanteSimples
            ? StatusRegimeIbsCbs.RecolhimentoNoSimples
            : StatusRegimeIbsCbs.NaoVerificado;
    }

    private static bool TextoIndicaOptante(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return false;
        }

        string norm = RemoverAcentos(valor).ToUpperInvariant().Trim();
        if (norm.Contains("NAO OPTANTE") || norm.Contains("NAO OPTOU"))
        {
            return false;
        }

        return norm.Contains("OPTANTE") || norm.StartsWith("SIM", StringComparison.Ordinal);
    }

    private static DetalhesConsultaPortal ExtrairDetalhes(string textoOriginal)
    {
        List<string> linhas = textoOriginal
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();

        string? sitSimples = ExtrairValorLinha(linhas, "SITUACAO NO SIMPLES NACIONAL:");
        string? sitSimei = ExtrairValorLinha(linhas, "SITUACAO NO SIMEI:");
        string? sitIbs = ExtrairValorLinha(linhas, "SITUACAO NO REGIME REGULAR DO IBS:");
        string? sitCbs = ExtrairValorLinha(linhas, "SITUACAO NO REGIME REGULAR DA CBS:");

        // Blocos expandidos ao clicar no botão "+ Mais informações"
        string? perAntSimples = ExtrairBlocoSecao(
            linhas,
            "OPCOES PELO SIMPLES NACIONAL EM PERIODOS ANTERIORES",
            MarcadoresFimSecao);

        string? perAntSimei = ExtrairBlocoSecao(
            linhas,
            "ENQUADRAMENTOS NO SIMEI EM PERIODOS ANTERIORES",
            MarcadoresFimSecao);

        string? perAntIbsCbs = ExtrairBlocoSecao(
            linhas,
            "OPCOES PELO REGIME REGULAR IBS/CBS EM PERIODOS ANTERIORES",
            MarcadoresFimSecao);

        string? evFutIbsCbs = ExtrairBlocoSecao(
            linhas,
            "EVENTOS FUTUROS (REGIME REGULAR IBS/CBS)",
            MarcadoresFimSecao);

        string? evFutSimples = ExtrairBlocoSecao(
            linhas,
            "EVENTOS FUTUROS (SIMPLES NACIONAL)",
            MarcadoresFimSecao);

        string? evFutSimei = ExtrairBlocoSecao(
            linhas,
            "EVENTOS FUTUROS (SIMEI)",
            MarcadoresFimSecao);

        string? perMeiTac = ExtrairBlocoSecao(
            linhas,
            "INFORMACOES DE PERIODOS COMO MEI TRANSPORTADOR AUTONOMO DE CARGAS",
            MarcadoresFimSecao);

        return new DetalhesConsultaPortal(
            SituacaoSimplesTexto: sitSimples,
            SituacaoSimeiTexto: sitSimei,
            SituacaoIbsTexto: sitIbs,
            SituacaoCbsTexto: sitCbs,
            PeriodosAnterioresSimples: perAntSimples,
            PeriodosAnterioresSimei: perAntSimei,
            PeriodosAnterioresIbsCbs: perAntIbsCbs,
            EventosFuturosSimples: evFutSimples,
            EventosFuturosSimei: evFutSimei,
            EventosFuturosIbsCbs: evFutIbsCbs,
            PeriodosMeiTac: perMeiTac);
    }

    private static readonly string[] MarcadoresFimSecao =
    [
        "OPCOES PELO SIMPLES NACIONAL EM PERIODOS ANTERIORES",
        "ENQUADRAMENTOS NO SIMEI EM PERIODOS ANTERIORES",
        "OPCOES PELO REGIME REGULAR IBS/CBS EM PERIODOS ANTERIORES",
        "EVENTOS FUTUROS (REGIME REGULAR IBS/CBS)",
        "EVENTOS FUTUROS (SIMPLES NACIONAL)",
        "EVENTOS FUTUROS (SIMEI)",
        "INFORMACOES DE PERIODOS COMO MEI TRANSPORTADOR AUTONOMO DE CARGAS",
        "VOLTAR",
        "GERAR PDF"
    ];

    private static string? ExtrairValorLinha(IReadOnlyList<string> linhas, string prefixoNormalizado)
    {
        foreach (string linha in linhas)
        {
            string norm = RemoverAcentos(linha).ToUpperInvariant();
            int idx = norm.IndexOf(prefixoNormalizado, StringComparison.Ordinal);
            if (idx >= 0)
            {
                int posDoisPontos = linha.IndexOf(':', idx);
                if (posDoisPontos >= 0 && posDoisPontos + 1 < linha.Length)
                {
                    string valor = linha[(posDoisPontos + 1)..].Trim();
                    if (!string.IsNullOrWhiteSpace(valor))
                    {
                        return valor;
                    }
                }
            }
        }

        return null;
    }

    private static string? ExtrairBlocoSecao(
        IReadOnlyList<string> linhas,
        string tituloNormalizado,
        string[] marcadoresFim)
    {
        int inicio = -1;
        for (int i = 0; i < linhas.Count; i++)
        {
            string norm = RemoverAcentos(linhas[i]).ToUpperInvariant();
            if (norm.StartsWith(tituloNormalizado, StringComparison.Ordinal))
            {
                inicio = i;
                break;
            }
        }

        if (inicio < 0)
        {
            return null;
        }

        // Caso o valor esteja na mesma linha após ':' (ex.: "Enquadramentos no SIMEI em Períodos Anteriores: Não Existem")
        string linhaTitulo = linhas[inicio];
        int doisPontos = linhaTitulo.IndexOf(':');
        if (doisPontos >= 0 && doisPontos + 1 < linhaTitulo.Length)
        {
            string inline = linhaTitulo[(doisPontos + 1)..].Trim();
            if (!string.IsNullOrWhiteSpace(inline))
            {
                return inline;
            }
        }

        var coletadas = new List<string>();
        for (int j = inicio + 1; j < linhas.Count; j++)
        {
            string atual = linhas[j];
            string atualNorm = RemoverAcentos(atual).ToUpperInvariant();

            if (marcadoresFim.Any(m => !string.Equals(m, tituloNormalizado, StringComparison.Ordinal)
                                       && atualNorm.StartsWith(m, StringComparison.Ordinal)))
            {
                break;
            }

            // Ignora linha de cabeçalho de tabela ("Data Inicial   Data Final   Detalhamento")
            if (atualNorm.Contains("DATA INICIAL") && atualNorm.Contains("DATA FINAL"))
            {
                continue;
            }

            // Compacta espaços/tabs múltiplos de células de tabela em um separador legível para planilha.
            string formatada = RegexEspacosTabela().Replace(atual, " | ");
            coletadas.Add(formatada);
        }

        if (coletadas.Count == 0)
        {
            return null;
        }

        return string.Join(" ; ", coletadas);
    }

    private static string? ExtrairRazaoSocial(string textoOriginal)
    {
        Match match = RazaoSocialRegex().Match(textoOriginal);
        if (!match.Success)
        {
            return null;
        }

        string valor = match.Groups[1].Value.Trim();
        return string.IsNullOrWhiteSpace(valor) ? null : valor;
    }

    private static string RemoverAcentos(string texto)
    {
        string decomposto = texto.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposto.Length);

        foreach (char c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"(?:Nome\s+Empresarial|Raz[aã]o\s+Social)\s*[:\-]\s*([^\r\n]+)", RegexOptions.IgnoreCase)]
    private static partial Regex RazaoSocialRegex();

    [GeneratedRegex(@"\t+|\s{2,}")]
    private static partial Regex RegexEspacosTabela();
}
