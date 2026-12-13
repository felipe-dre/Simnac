namespace Simnac.Core.Models;

/// <summary>
/// Registro persistido na Camada 2 (SQLite) contendo o histórico consolidado de um CNPJ.
/// </summary>
public sealed record RegistroCacheEmpresa(
    string CnpjCompleto,
    string CnpjBasico,
    string? RazaoSocial,
    StatusSimplesNacional StatusSimples,
    StatusRegimeIbsCbs StatusIbsCbs,
    OrigemResultado Origem,
    DateTimeOffset UltimaVerificacaoUtc,
    string? Observacao = null,
    DetalhesConsultaPortal? Detalhes = null)
{
    /// <summary>
    /// Indica se o registro ainda está dentro da janela de validade configurada (ex.: 30, 60 ou 90 dias).
    /// </summary>
    public bool EstaValido(DateTimeOffset referenciaUtc, int diasValidade)
    {
        if (diasValidade <= 0)
        {
            return false;
        }

        return UltimaVerificacaoUtc.AddDays(diasValidade) >= referenciaUtc;
    }
}

/// <summary>
/// Metadados de um lote processado no Simnac.
/// </summary>
public sealed record LoteProcessamento(
    long Id,
    string NomeArquivoOrigem,
    DateTimeOffset CriadoEmUtc,
    int TotalImportados,
    int TotalDescartadosOffline,
    int TotalAtendidosPeloCache,
    int TotalEnfileiradosWeb);

/// <summary>
/// Item individual da fila de processamento vinculado a um lote.
/// </summary>
public sealed record ItemFilaConsulta(
    long Id,
    long LoteId,
    string CnpjCompleto,
    string CnpjBasico,
    string? RazaoSocial,
    StatusItemFila StatusFila,
    StatusSimplesNacional StatusSimples,
    StatusRegimeIbsCbs StatusIbsCbs,
    int Tentativas,
    string? MensagemErro,
    DateTimeOffset AtualizadoEmUtc,
    DetalhesConsultaPortal? Detalhes = null);

/// <summary>
/// Resumo retornado ao final do pipeline offline (Camada 1 + Camada 2).
/// </summary>
public sealed record ResumoTriagemLote(
    LoteProcessamento Lote,
    ResultadoImportacaoLote Importacao,
    int OptantesSimplesNaBase,
    int NaoEncontradosNaBase,
    int DescartadosNaoOptantesOuMei,
    int ReaproveitadosDoCache,
    int PendentesParaWebView,
    TimeSpan TempoTriagemOffline);

/// <summary>
/// Resultado estruturado obtido após interpretação do HTML/texto retornado pelo portal da Receita Federal.
/// </summary>
public sealed record ResultadoConsultaPortal(
    string CnpjCompleto,
    StatusSimplesNacional StatusSimples,
    StatusRegimeIbsCbs StatusIbsCbs,
    string? RazaoSocialDetectada,
    string? Observacao,
    DateTimeOffset ConsultadoEmUtc,
    DetalhesConsultaPortal? Detalhes = null);
