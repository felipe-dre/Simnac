using Simnac.Core.Models;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Contrato da Camada 2 — Persistência de cache local, lotes e filas de consulta em SQLite.
/// </summary>
public interface ICacheRepository
{
    Task InicializarAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, RegistroCacheEmpresa>> ObterCachePorCnpjsAsync(
        IEnumerable<string> cnpjsCompletos,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RegistroCacheEmpresa>> ListarCacheAsync(
        string? filtroTexto = null,
        int limite = 500,
        CancellationToken cancellationToken = default);

    Task SalvarCacheEmLoteAsync(
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Mescla registros vindos da pasta compartilhada preservando sempre a consulta mais recente (Last-Write-Wins).
    /// </summary>
    Task<int> MesclarCacheMaisRecenteAsync(
        IEnumerable<RegistroCacheEmpresa> registros,
        CancellationToken cancellationToken = default);

    Task<bool> ArquivoSyncJaImportadoAsync(string nomeArquivo, long tamanhoBytes, CancellationToken cancellationToken = default);

    Task RegistrarArquivoSyncImportadoAsync(string nomeArquivo, long tamanhoBytes, CancellationToken cancellationToken = default);

    Task EnfileirarPublicacaoPendenteAsync(string pastaEquipe, IEnumerable<RegistroCacheEmpresa> registros, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RegistroCacheEmpresa>> ListarPublicacoesPendentesAsync(string pastaEquipe, CancellationToken cancellationToken = default);

    Task RemoverPublicacoesPendentesAsync(string pastaEquipe, IEnumerable<string> cnpjsCompletos, CancellationToken cancellationToken = default);

    Task<long> CriarLoteComItensAsync(
        LoteProcessamento lote,
        IEnumerable<ItemFilaConsulta> itens,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LoteProcessamento>> ListarLotesRecentesAsync(
        int limite = 20,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemFilaConsulta>> ListarItensFilaPorLoteAsync(
        long loteId,
        StatusItemFila? filtroStatus = null,
        CancellationToken cancellationToken = default);

    Task AtualizarItemFilaAsync(
        long itemId,
        StatusItemFila novoStatus,
        StatusSimplesNacional statusSimples,
        StatusRegimeIbsCbs statusIbsCbs,
        int tentativas,
        string? mensagemErro,
        CancellationToken cancellationToken = default,
        DetalhesConsultaPortal? detalhes = null);

    Task<int> ContarTotalCacheAsync(CancellationToken cancellationToken = default);

    Task<RegistroBaseReceitaLocal?> ObterUltimaBaseReceitaAsync(CancellationToken cancellationToken = default);

    Task<long> SalvarBaseReceitaAsync(RegistroBaseReceitaLocal registro, CancellationToken cancellationToken = default);

    Task AtualizarTotalRegistrosBaseReceitaAsync(long registroId, long totalRegistros, CancellationToken cancellationToken = default);
}
