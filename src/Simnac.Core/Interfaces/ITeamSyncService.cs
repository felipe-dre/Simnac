using Simnac.Core.Models;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Contrato do serviço de sincronização compartilhada entre máquinas via pasta sincronizada
/// do SharePoint / OneDrive (padrão Append-Only + consolidação imutável sem conflitos).
/// Autor: Felipe S — 2026-12-13
/// </summary>
public interface ITeamSyncService
{
    /// <summary>
    /// Cria a estrutura padrão pronta para arrastar ao SharePoint (base_mensal, consultas, consolidado, atualizacoes + LEIA-ME.txt).
    /// </summary>
    void InicializarEstruturaCompartilhada(string pastaRaizCompartilhada);

    /// <summary>
    /// Publica registros recém-consultados como um arquivo JSONL imutável e único em consultas\.
    /// </summary>
    Task<ResultadoPublicacaoEquipe> PublicarConsultasAsync(
        string pastaRaizCompartilhada,
        IEnumerable<RegistroCacheEmpresa> registros,
        string? nomeUsuario = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Importa arquivos novos de consolidado\ e consultas\ para o SQLite local aplicando Last-Write-Wins
    /// e, quando aplicável, executa a consolidação frequente segura dos arquivos pendentes.
    /// </summary>
    Task<ResultadoSincronizacaoEquipe> SincronizarEConsolidarAsync(
        string pastaRaizCompartilhada,
        bool forcarConsolidacao = false,
        TimeSpan? idadeMinimaSeguranca = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Publica uma base mensal local na pasta base_mensal\ da equipe (evitando sobrescrever competência mais recente)
    /// e limpa versões anteriores no padrão Simples_MM_AAAA.zip após sucesso.
    /// </summary>
    Task<string?> PublicarBaseMensalCompartilhadaAsync(
        string pastaRaizCompartilhada,
        string caminhoArquivoLocal,
        string? competencia = null,
        CancellationToken cancellationToken = default);
}
