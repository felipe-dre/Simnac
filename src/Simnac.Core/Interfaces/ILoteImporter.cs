using Simnac.Core.Models;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Contrato para importação de lotes de CNPJs a partir de arquivos CSV, TXT ou planilhas Excel (.xlsx).
/// </summary>
public interface ILoteImporter
{
    Task<ResultadoImportacaoLote> ImportarAsync(
        string caminhoArquivo,
        CancellationToken cancellationToken = default);
}
