namespace Simnac.Core.Models;

/// <summary>
/// Resumo retornado após sincronizar a pasta compartilhada da equipe (SharePoint/OneDrive)
/// com o banco SQLite local.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed record ResultadoSincronizacaoEquipe(
    int ArquivosImportados,
    int EmpresasMescladas,
    bool ConsolidacaoExecutada,
    int ArquivosConsolidadosRemovidos,
    string? CaminhoBaseMensalCompartilhada,
    string? CaminhoAtualizacoesCompartilhado,
    string Mensagem);

/// <summary>
/// Resultado da publicação de um lote recém-consultado na pasta imutável consultas\ do SharePoint/OneDrive.
/// </summary>
public sealed record ResultadoPublicacaoEquipe(
    bool Publicado,
    int QuantidadeRegistros,
    string? CaminhoArquivoGerado,
    string Mensagem);
