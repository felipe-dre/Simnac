namespace Simnac.Core.Services;

/// <summary>
/// Parâmetros padrão da operação em 3 camadas (janela de validade do cache e cadência do motor web).
/// </summary>
public sealed class ConsultaQueueSettings
{
    /// <summary>
    /// Janela de validade padrão (em dias) para reaproveitamento de resultados no cache SQLite.
    /// </summary>
    public int DiasValidadeCache { get; init; } = 30;

    /// <summary>
    /// Pausa mínima (em segundos) entre consultas no portal da Receita Federal para mitigar bloqueios.
    /// </summary>
    public int PausaMinimaSegundos { get; init; } = 3;

    /// <summary>
    /// Pausa máxima (em segundos) para composição do intervalo aleatório (jitter).
    /// </summary>
    public int PausaMaximaSegundos { get; init; } = 7;

    /// <summary>
    /// Quando verdadeiro, envia à fila web CNPJs não encontrados no Simples.zip mensal
    /// (cobrindo empresas recém-abertas após a data de corte da Receita).
    /// </summary>
    public bool ConsultarNaoEncontradosNaBaseOffline { get; init; } = true;
}
