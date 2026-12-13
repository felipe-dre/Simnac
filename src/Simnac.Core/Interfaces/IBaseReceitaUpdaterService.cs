using Simnac.Core.Models;

namespace Simnac.Core.Interfaces;

/// <summary>
/// Contrato do serviço de descoberta automática, download resiliente e controle de versão
/// da base pública Simples.zip da Receita Federal (com fallback para mirror).
/// </summary>
public interface IBaseReceitaUpdaterService
{
    Task<RegistroBaseReceitaLocal?> ObterBaseLocalAsync(CancellationToken cancellationToken = default);

    Task<BaseReceitaDisponivel> DescobrirUltimaVersaoDisponivelAsync(CancellationToken cancellationToken = default);

    Task<ResultadoVerificacaoBase> VerificarStatusAsync(CancellationToken cancellationToken = default);

    Task<ResultadoAtualizacaoBase> VerificarEBaixarAsync(
        bool forcarAtualizacao = false,
        IProgress<BaseDownloadProgress>? progresso = null,
        CancellationToken cancellationToken = default);
}
