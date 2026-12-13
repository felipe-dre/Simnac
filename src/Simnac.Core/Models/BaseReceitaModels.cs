namespace Simnac.Core.Models;

/// <summary>
/// Origem remota utilizada para descoberta e download do arquivo Simples.zip.
/// </summary>
public enum FonteBaseReceita
{
    ReceitaFederal = 1,
    MirrorCasaDosDados = 2
}

/// <summary>
/// Metadados de uma competência da base Simples.zip localizada em um servidor remoto.
/// </summary>
/// <param name="Competencia">Competência canônica no formato AAAA-MM (usada para comparação de versão).</param>
/// <param name="PastaOrigem">Pasta original no servidor (AAAA-MM na Receita Federal ou AAAA-MM-DD no mirror).</param>
/// <param name="UrlDownload">URL completa para download do arquivo Simples.zip.</param>
/// <param name="Fonte">Servidor de origem (Receita Federal ou Mirror Casa dos Dados).</param>
public sealed record BaseReceitaDisponivel(
    string Competencia,
    string PastaOrigem,
    string UrlDownload,
    FonteBaseReceita Fonte);

/// <summary>
/// Registro persistido no SQLite local com o histórico da base Simples.zip baixada.
/// </summary>
public sealed record RegistroBaseReceitaLocal(
    long Id,
    string Competencia,
    string PastaOrigem,
    FonteBaseReceita Fonte,
    DateTimeOffset BaixadoEmUtc,
    long TamanhoBytes,
    string CaminhoArquivo,
    long? TotalRegistros = null);

/// <summary>
/// Relatório contínuo de progresso emitido durante a descoberta e download via streaming do Simples.zip.
/// </summary>
public sealed record BaseDownloadProgress(
    FonteBaseReceita Fonte,
    string Competencia,
    long BytesBaixados,
    long? TotalBytes,
    double PercentualConcluido,
    double VelocidadeBytesPorSegundo,
    string MensagemStatus);

/// <summary>
/// Resultado da comparação entre a versão local registrada no SQLite e a competência mais recente online.
/// </summary>
public sealed record ResultadoVerificacaoBase(
    RegistroBaseReceitaLocal? BaseLocal,
    BaseReceitaDisponivel? BaseRemota,
    bool EstaAtualizada,
    bool ArquivoLocalIntegro,
    string Mensagem);

/// <summary>
/// Resultado consolidado da operação de verificação e download da base Simples.zip.
/// </summary>
public sealed record ResultadoAtualizacaoBase(
    bool DownloadRealizado,
    bool JaEstavaAtualizada,
    RegistroBaseReceitaLocal RegistroLocal,
    string Mensagem);
