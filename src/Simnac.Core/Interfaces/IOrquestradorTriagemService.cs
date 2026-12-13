using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Orquestra o fluxo completo das Camadas 1 e 2:
/// Importação do lote -> Triagem Offline (DuckDB) -> Verificação de Cache (SQLite) -> Geração da Fila Web.
/// </summary>
public interface IOrquestradorTriagemService
{
    Task<ResumoTriagemLote> ExecutarTriagemAsync(
        string caminhoArquivoLote,
        string? caminhoBaseSimples,
        ConsultaQueueSettings configuracoes,
        IProgress<string>? progresso = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Interpreta o texto extraído da página de resultado da Receita Federal para classificação estruturada.
/// </summary>
public interface IResultadoReceitaParser
{
    ResultadoConsultaPortal Interpretar(string cnpjCompleto, string textoBrutoPagina, DateTimeOffset? referenciaUtc = null);
}

/// <summary>
/// Exporta os resultados consolidados de um lote ou da base de empresas consultadas para CSV ou Excel (.xlsx),
/// respeitando a seleção personalizada de colunas escolhida pelo usuário.
/// </summary>
public interface IExportadorResultadosService
{
    Task ExportarCsvAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null);

    Task ExportarExcelAsync(
        string caminhoDestino,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null);

    Task ExportarBaseCsvAsync(
        string caminhoDestino,
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null);

    Task ExportarBaseExcelAsync(
        string caminhoDestino,
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default,
        ExportacaoColunasConfig? colunas = null);
}
