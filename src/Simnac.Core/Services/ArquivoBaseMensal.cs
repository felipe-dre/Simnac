using System.Globalization;
using System.Text.RegularExpressions;

namespace Simnac.Core.Services;

/// <summary>
/// Utilitário para padronização de nomes, extração de competência e limpeza de versões
/// da base mensal pública da Receita Federal (<c>Simples_MM_AAAA.zip</c> e legado <c>Simples.zip</c>).
/// </summary>
public static partial class ArquivoBaseMensal
{
    public const string NomeLegado = "Simples.zip";

    /// <summary>
    /// Gera o nome padronizado <c>Simples_MM_AAAA.zip</c> a partir de uma competência canônica <c>AAAA-MM</c>.
    /// </summary>
    public static string GerarNomeArquivo(string? competencia)
    {
        if (CompetenciaValida(competencia))
        {
            string ano = competencia![..4];
            string mes = competencia[5..7];
            return $"Simples_{mes}_{ano}.zip";
        }

        return NomeLegado;
    }

    /// <summary>
    /// Resolve o caminho completo do arquivo mensal no diretório informado para a competência <c>AAAA-MM</c>.
    /// </summary>
    public static string ObterCaminhoNoDiretorio(string diretorio, string? competencia)
    {
        return Path.Combine(diretorio, GerarNomeArquivo(competencia));
    }

    /// <summary>
    /// Tenta extrair a competência canônica (<c>AAAA-MM</c>) a partir do nome ou caminho do arquivo
    /// no padrão <c>Simples_MM_AAAA.zip</c>.
    /// </summary>
    public static bool TentarExtrairCompetencia(string? caminhoOuNome, out string competencia)
    {
        competencia = string.Empty;
        if (string.IsNullOrWhiteSpace(caminhoOuNome))
        {
            return false;
        }

        string nome = Path.GetFileName(caminhoOuNome.Trim());
        Match match = RegexNomePadrao().Match(nome);
        if (!match.Success)
        {
            return false;
        }

        string mes = match.Groups[1].Value;
        string ano = match.Groups[2].Value;
        string candidato = $"{ano}-{mes}";
        if (!CompetenciaValida(candidato))
        {
            return false;
        }

        competencia = candidato;
        return true;
    }

    /// <summary>
    /// Indica se o nome/caminho segue o padrão versionado <c>Simples_MM_AAAA.zip</c>.
    /// </summary>
    public static bool EhArquivoMensalPadrao(string? caminhoOuNome)
    {
        return TentarExtrairCompetencia(caminhoOuNome, out _);
    }

    /// <summary>
    /// Indica se o nome/caminho corresponde ao arquivo legado <c>Simples.zip</c>.
    /// </summary>
    public static bool EhArquivoLegado(string? caminhoOuNome)
    {
        if (string.IsNullOrWhiteSpace(caminhoOuNome))
        {
            return false;
        }

        return Path.GetFileName(caminhoOuNome.Trim())
            .Equals(NomeLegado, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Indica se o arquivo é reconhecido como base mensal (padrão <c>Simples_MM_AAAA.zip</c> ou legado <c>Simples.zip</c>).
    /// </summary>
    public static bool EhBaseMensalReconhecida(string? caminhoOuNome)
    {
        return EhArquivoMensalPadrao(caminhoOuNome) || EhArquivoLegado(caminhoOuNome);
    }

    /// <summary>
    /// Formata uma competência <c>AAAA-MM</c> para exibição amigável <c>MM/AAAA</c>.
    /// </summary>
    public static string FormatarCompetenciaExibicao(string? competencia)
    {
        if (!CompetenciaValida(competencia))
        {
            return string.IsNullOrWhiteSpace(competencia) ? "Não identificada" : competencia.Trim();
        }

        return $"{competencia![5..7]}/{competencia[..4]}";
    }

    /// <summary>
    /// Valida se a competência está no formato canônico <c>AAAA-MM</c>.
    /// </summary>
    public static bool CompetenciaValida(string? competencia)
    {
        if (string.IsNullOrWhiteSpace(competencia) || competencia.Length != 7 || competencia[4] != '-')
        {
            return false;
        }

        return int.TryParse(competencia[..4], NumberStyles.None, CultureInfo.InvariantCulture, out int ano)
            && int.TryParse(competencia[5..7], NumberStyles.None, CultureInfo.InvariantCulture, out int mes)
            && ano is >= 2000 and <= 2100
            && mes is >= 1 and <= 12;
    }

    /// <summary>
    /// Compara duas competências canônicas (<c>AAAA-MM</c>). Valores nulos/inválidos são considerados menores.
    /// </summary>
    public static int CompararCompetencias(string? a, string? b)
    {
        bool aValida = CompetenciaValida(a);
        bool bValida = CompetenciaValida(b);

        if (!aValida && !bValida)
        {
            return 0;
        }

        if (!aValida)
        {
            return -1;
        }

        if (!bValida)
        {
            return 1;
        }

        return string.CompareOrdinal(a, b);
    }

    /// <summary>
    /// Localiza a base mensal mais recente no diretório informado:
    /// prioriza o maior <c>Simples_MM_AAAA.zip</c> (por competência e data de escrita) e, se não houver,
    /// faz fallback para o arquivo legado <c>Simples.zip</c>.
    /// </summary>
    public static string? LocalizarMaisRecenteNoDiretorio(string? diretorio)
    {
        if (string.IsNullOrWhiteSpace(diretorio) || !Directory.Exists(diretorio))
        {
            return null;
        }

        string? melhorPadrao = null;
        string? melhorCompetencia = null;
        DateTime melhorEscritaUtc = DateTime.MinValue;
        string? legado = null;

        try
        {
            foreach (string arquivo in Directory.EnumerateFiles(diretorio, "*.zip", SearchOption.TopDirectoryOnly))
            {
                if (TentarExtrairCompetencia(arquivo, out string competencia))
                {
                    DateTime escritaUtc = File.GetLastWriteTimeUtc(arquivo);
                    int cmp = CompararCompetencias(competencia, melhorCompetencia);
                    if (melhorPadrao is null || cmp > 0 || (cmp == 0 && escritaUtc > melhorEscritaUtc))
                    {
                        melhorPadrao = arquivo;
                        melhorCompetencia = competencia;
                        melhorEscritaUtc = escritaUtc;
                    }
                }
                else if (EhArquivoLegado(arquivo))
                {
                    legado = arquivo;
                }
            }
        }
        catch
        {
            return null;
        }

        return melhorPadrao ?? legado;
    }

    /// <summary>
    /// Remove versões anteriores reconhecidas pelo padrão <c>Simples_MM_AAAA.zip</c> no diretório,
    /// preservando o arquivo atual e sem remover automaticamente o arquivo legado <c>Simples.zip</c>.
    /// </summary>
    public static int RemoverVersoesAnterioresNoDiretorio(string? diretorio, string caminhoPreservar)
    {
        if (string.IsNullOrWhiteSpace(diretorio) || !Directory.Exists(diretorio))
        {
            return 0;
        }

        string caminhoPreservarFull = Path.GetFullPath(caminhoPreservar);
        int removidos = 0;

        try
        {
            foreach (string arquivo in Directory.EnumerateFiles(diretorio, "*.zip", SearchOption.TopDirectoryOnly))
            {
                if (!EhArquivoMensalPadrao(arquivo))
                {
                    continue;
                }

                if (Path.GetFullPath(arquivo).Equals(caminhoPreservarFull, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    File.Delete(arquivo);
                    removidos++;
                }
                catch
                {
                    // Arquivo pode estar em uso por outra operação; ignora sem falhar a atualização.
                }
            }
        }
        catch
        {
            // Ignora falha de enumeração do diretório.
        }

        return removidos;
    }

    [GeneratedRegex(@"^Simples_(\d{2})_(\d{4})\.zip$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegexNomePadrao();
}
