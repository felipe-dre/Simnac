using Simnac.Core.Models;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Contrato da Camada 1 — Triagem offline em massa via DuckDB sobre a base pública Simples.zip, CSV ou Parquet.
/// </summary>
public interface ITriagemOfflineService
{
    /// <summary>
    /// Verifica se o arquivo de base pública informado existe e possui extensão compatível (.zip, .csv, .parquet ou dump RFB).
    /// </summary>
    Task<bool> ValidarBaseAsync(string caminhoArquivoBase, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cruza uma lista de CNPJs Básicos (8 caracteres TEXT) contra a base pública da Receita Federal
    /// utilizando DuckDB.NET e retorna um dicionário indexado por CNPJ Básico.
    /// </summary>
    Task<IReadOnlyDictionary<string, RegistroSimplesOffline>> ConsultarLoteOfflineAsync(
        string caminhoArquivoBase,
        IEnumerable<string> cnpjsBasicos,
        IProgress<string>? progresso = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta o total de empresas presentes na base pública (Simples.zip, CSV ou Parquet) via leitura em streaming.
    /// </summary>
    Task<long> ContarRegistrosBaseAsync(
        string caminhoArquivoBase,
        CancellationToken cancellationToken = default);
}
