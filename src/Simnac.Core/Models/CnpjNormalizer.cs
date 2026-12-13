using System.Text;

namespace Simnac.Core.Models;

/// <summary>
/// Utilitário de normalização de CNPJ sempre tratado como texto (string).
/// Preserva zeros à esquerda e já suporta caracteres alfanuméricos previstos no novo padrão da Receita Federal.
/// </summary>
public static class CnpjNormalizer
{
    public const int TamanhoCnpjCompleto = 14;
    public const int TamanhoCnpjBasico = 8;

    /// <summary>
    /// Remove pontuação (., /, -, espaços) e padroniza letras em maiúsculo sem converter para número.
    /// </summary>
    public static string Normalizar(string? valorBruto)
    {
        if (string.IsNullOrWhiteSpace(valorBruto))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(TamanhoCnpjCompleto);
        foreach (char c in valorBruto)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToUpperInvariant(c));
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Retorna os 8 primeiros caracteres (CNPJ Básico) utilizados como chave de junção na base pública Simples.zip.
    /// </summary>
    public static string ExtrairCnpjBasico(string? valorBruto)
    {
        string normalizado = Normalizar(valorBruto);
        if (normalizado.Length < TamanhoCnpjBasico)
        {
            return string.Empty;
        }

        return normalizado[..TamanhoCnpjBasico];
    }

    /// <summary>
    /// Valida apenas o formato estrutural (14 caracteres alfanuméricos após limpeza),
    /// mantendo compatibilidade tanto com CNPJs numéricos tradicionais quanto alfanuméricos.
    /// </summary>
    public static bool PossuiFormatoValido(string? valorBruto)
    {
        string normalizado = Normalizar(valorBruto);
        return normalizado.Length == TamanhoCnpjCompleto;
    }
}
