using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Interpreta o texto extraído da página de Consulta Optantes da Receita Federal
/// para identificar o enquadramento no Simples Nacional, SIMEI e a opção pelo Regime Regular de IBS/CBS.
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
        string texto = RemoverAcentos(textoBrutoPagina ?? string.Empty).ToUpperInvariant();

        StatusSimplesNacional statusSimples = ClassificarSimples(texto);
        StatusRegimeIbsCbs statusIbsCbs = ClassificarIbsCbs(texto, statusSimples);
        string? razaoSocial = ExtrairRazaoSocial(textoBrutoPagina ?? string.Empty);

        return new ResultadoConsultaPortal(
            CnpjCompleto: cnpj,
            StatusSimples: statusSimples,
            StatusIbsCbs: statusIbsCbs,
            RazaoSocialDetectada: razaoSocial,
            Observacao: string.IsNullOrWhiteSpace(texto) ? "Página retornou conteúdo vazio." : null,
            ConsultadoEmUtc: dataConsulta);
    }

    private static StatusSimplesNacional ClassificarSimples(string textoNormalizado)
    {
        if (string.IsNullOrWhiteSpace(textoNormalizado))
        {
            return StatusSimplesNacional.Desconhecido;
        }

        if (textoNormalizado.Contains("ENQUADRADO NO SIMEI") &&
            !textoNormalizado.Contains("NAO ENQUADRADO NO SIMEI"))
        {
            return StatusSimplesNacional.Mei;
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

    private static StatusRegimeIbsCbs ClassificarIbsCbs(string textoNormalizado, StatusSimplesNacional statusSimples)
    {
        if (statusSimples is StatusSimplesNacional.NaoOptante or StatusSimplesNacional.Mei)
        {
            return StatusRegimeIbsCbs.NaoAplicavel;
        }

        bool mencionaIbsCbs = textoNormalizado.Contains("IBS") || textoNormalizado.Contains("CBS");
        if (mencionaIbsCbs)
        {
            if (textoNormalizado.Contains("NAO OPTANTE PELO REGIME REGULAR") ||
                textoNormalizado.Contains("NAO OPTOU PELO REGIME REGULAR") ||
                textoNormalizado.Contains("RECOLHIMENTO PELO SIMPLES"))
            {
                return StatusRegimeIbsCbs.RecolhimentoNoSimples;
            }

            if (textoNormalizado.Contains("REGIME REGULAR"))
            {
                return StatusRegimeIbsCbs.RegimeRegular;
            }
        }

        return statusSimples == StatusSimplesNacional.OptanteSimples
            ? StatusRegimeIbsCbs.RecolhimentoNoSimples
            : StatusRegimeIbsCbs.NaoVerificado;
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
}
