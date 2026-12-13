namespace Simnac.Core.Models;

/// <summary>
/// Representa um registro de entrada importado de uma planilha/CSV de lote.
/// Todos os identificadores de CNPJ são mantidos como string para preservar zeros à esquerda
/// e garantir compatibilidade com o futuro CNPJ alfanumérico.
/// </summary>
public sealed record EmpresaEntrada(
    string CnpjCompleto,
    string CnpjBasico,
    string? RazaoSocial = null,
    int LinhaOrigem = 0);

/// <summary>
/// Detalhe de uma linha rejeitada durante a importação do lote.
/// </summary>
public sealed record LinhaInvalidaImportacao(
    int NumeroLinha,
    string ValorBruto,
    string Motivo);

/// <summary>
/// Resultado consolidado da importação de um arquivo de lote (CSV, TXT ou XLSX).
/// </summary>
public sealed record ResultadoImportacaoLote(
    string CaminhoArquivo,
    IReadOnlyList<EmpresaEntrada> EmpresasValidas,
    int TotalLinhasLidas,
    int DuplicadosRemovidos,
    IReadOnlyList<LinhaInvalidaImportacao> LinhasInvalidas);
