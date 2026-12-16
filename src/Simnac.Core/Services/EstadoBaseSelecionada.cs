using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Representa o estado consolidado da base mensal atualmente selecionada no aplicativo,
/// distinguindo o arquivo efetivamente em uso de metadados gravados para outro arquivo.
/// </summary>
public sealed record EstadoBaseSelecionada(
    string? CaminhoArquivo,
    string NomeArquivo,
    bool Disponivel,
    string? Competencia,
    string CompetenciaExibicao,
    bool MetadadoCorresponde,
    DateTimeOffset? AtualizadoEmUtc,
    FonteBaseReceita? Fonte,
    long? TotalRegistros,
    long? TamanhoBytes,
    bool EhBaseCompartilhada)
{
    public static EstadoBaseSelecionada Avaliar(
        string? caminhoSelecionado,
        RegistroBaseReceitaLocal? registroLocal,
        string? pastaEquipe = null)
    {
        if (string.IsNullOrWhiteSpace(caminhoSelecionado))
        {
            return new EstadoBaseSelecionada(
                CaminhoArquivo: null,
                NomeArquivo: ArquivoBaseMensal.NomeLegado,
                Disponivel: false,
                Competencia: null,
                CompetenciaExibicao: "Não identificada",
                MetadadoCorresponde: false,
                AtualizadoEmUtc: null,
                Fonte: null,
                TotalRegistros: null,
                TamanhoBytes: null,
                EhBaseCompartilhada: false);
        }

        string caminhoNormalizado = caminhoSelecionado.Trim();
        string nomeArquivo = Path.GetFileName(caminhoNormalizado);
        bool disponivel = File.Exists(caminhoNormalizado);
        long? tamanhoAtual = null;
        DateTimeOffset? dataArquivoUtc = null;

        if (disponivel)
        {
            try
            {
                var info = new FileInfo(caminhoNormalizado);
                tamanhoAtual = info.Length;
                dataArquivoUtc = new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero);
            }
            catch
            {
                disponivel = false;
            }
        }

        bool temCompetenciaNoNome = ArquivoBaseMensal.TentarExtrairCompetencia(nomeArquivo, out string competenciaNome);
        bool ehCompartilhada = !string.IsNullOrWhiteSpace(pastaEquipe)
            && CaminhoEstaDentroDe(caminhoNormalizado, pastaEquipe);

        bool metadadoCorresponde = VerificarCorrespondenciaMetadado(
            caminhoNormalizado,
            tamanhoAtual,
            temCompetenciaNoNome ? competenciaNome : null,
            registroLocal);

        string? competenciaFinal = temCompetenciaNoNome
            ? competenciaNome
            : metadadoCorresponde ? registroLocal!.Competencia : null;

        DateTimeOffset? atualizadoEmUtc = metadadoCorresponde
            ? registroLocal!.BaixadoEmUtc
            : dataArquivoUtc;

        FonteBaseReceita? fonte = metadadoCorresponde ? registroLocal!.Fonte : null;
        long? totalRegistros = metadadoCorresponde ? registroLocal!.TotalRegistros : null;

        return new EstadoBaseSelecionada(
            CaminhoArquivo: caminhoNormalizado,
            NomeArquivo: string.IsNullOrWhiteSpace(nomeArquivo) ? ArquivoBaseMensal.NomeLegado : nomeArquivo,
            Disponivel: disponivel,
            Competencia: competenciaFinal,
            CompetenciaExibicao: ArquivoBaseMensal.FormatarCompetenciaExibicao(competenciaFinal),
            MetadadoCorresponde: metadadoCorresponde,
            AtualizadoEmUtc: atualizadoEmUtc,
            Fonte: fonte,
            TotalRegistros: totalRegistros,
            TamanhoBytes: tamanhoAtual ?? (metadadoCorresponde ? registroLocal!.TamanhoBytes : null),
            EhBaseCompartilhada: ehCompartilhada);
    }

    private static bool VerificarCorrespondenciaMetadado(
        string caminhoSelecionado,
        long? tamanhoAtual,
        string? competenciaNome,
        RegistroBaseReceitaLocal? registroLocal)
    {
        if (registroLocal is null)
        {
            return false;
        }

        bool mesmoCaminho = !string.IsNullOrWhiteSpace(registroLocal.CaminhoArquivo)
            && CaminhosIguais(caminhoSelecionado, registroLocal.CaminhoArquivo);

        if (mesmoCaminho)
        {
            if (tamanhoAtual.HasValue && registroLocal.TamanhoBytes > 0 && tamanhoAtual.Value != registroLocal.TamanhoBytes)
            {
                return false;
            }

            return true;
        }

        // Quando o arquivo foi copiado para a pasta compartilhada, aceita correspondência se competência e tamanho coincidirem.
        if (!string.IsNullOrWhiteSpace(competenciaNome)
            && ArquivoBaseMensal.CompararCompetencias(competenciaNome, registroLocal.Competencia) == 0
            && tamanhoAtual.HasValue
            && registroLocal.TamanhoBytes > 0
            && tamanhoAtual.Value == registroLocal.TamanhoBytes)
        {
            return true;
        }

        return false;
    }

    private static bool CaminhosIguais(string a, string b)
    {
        try
        {
            return Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return a.Equals(b, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool CaminhoEstaDentroDe(string caminho, string diretorioBase)
    {
        try
        {
            string fullCaminho = Path.GetFullPath(caminho);
            string fullBase = Path.GetFullPath(diretorioBase).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return fullCaminho.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
