namespace Simnac.Core.Models;

/// <summary>
/// Registro extraído da base pública mensal da Receita Federal (Simples.zip ou Parquet).
/// Layout CSV da Receita: 7 colunas sem cabeçalho, separador ';', codificação ISO-8859-1.
/// </summary>
public sealed record RegistroSimplesOffline(
    string CnpjBasico,
    bool OptanteSimples,
    string? DataOpcaoSimples,
    string? DataExclusaoSimples,
    bool OptanteMei,
    string? DataOpcaoMei,
    string? DataExclusaoMei)
{
    /// <summary>
    /// Classifica o enquadramento offline conforme a regra de negócio da Camada 1:
    /// MEI e Não Optantes são barrados antes de ir para a fila do WebView2.
    /// </summary>
    public StatusSimplesNacional ClassificarStatus()
    {
        if (OptanteMei)
        {
            return StatusSimplesNacional.Mei;
        }

        return OptanteSimples
            ? StatusSimplesNacional.OptanteSimples
            : StatusSimplesNacional.NaoOptante;
    }
}
