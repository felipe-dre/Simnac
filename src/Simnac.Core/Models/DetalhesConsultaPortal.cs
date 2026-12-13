using System.Text.Json;

namespace Simnac.Core.Models;

/// <summary>
/// Informações detalhadas extraídas da tela de resultado da Receita Federal,
/// incluindo os blocos expandidos ao clicar no botão "+ Mais informações".
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed record DetalhesConsultaPortal(
    string? SituacaoSimplesTexto = null,
    string? SituacaoSimeiTexto = null,
    string? SituacaoIbsTexto = null,
    string? SituacaoCbsTexto = null,
    string? PeriodosAnterioresSimples = null,
    string? PeriodosAnterioresSimei = null,
    string? PeriodosAnterioresIbsCbs = null,
    string? EventosFuturosSimples = null,
    string? EventosFuturosSimei = null,
    string? EventosFuturosIbsCbs = null,
    string? PeriodosMeiTac = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public bool PossuiAlgumDado =>
        !string.IsNullOrWhiteSpace(SituacaoSimplesTexto)
        || !string.IsNullOrWhiteSpace(SituacaoSimeiTexto)
        || !string.IsNullOrWhiteSpace(SituacaoIbsTexto)
        || !string.IsNullOrWhiteSpace(SituacaoCbsTexto)
        || !string.IsNullOrWhiteSpace(PeriodosAnterioresSimples)
        || !string.IsNullOrWhiteSpace(PeriodosAnterioresSimei)
        || !string.IsNullOrWhiteSpace(PeriodosAnterioresIbsCbs)
        || !string.IsNullOrWhiteSpace(EventosFuturosSimples)
        || !string.IsNullOrWhiteSpace(EventosFuturosSimei)
        || !string.IsNullOrWhiteSpace(EventosFuturosIbsCbs)
        || !string.IsNullOrWhiteSpace(PeriodosMeiTac);

    public static string? SerializarJson(DetalhesConsultaPortal? detalhes)
    {
        if (detalhes is null || !detalhes.PossuiAlgumDado)
        {
            return null;
        }

        return JsonSerializer.Serialize(detalhes, JsonOptions);
    }

    public static DetalhesConsultaPortal? DesserializarJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<DetalhesConsultaPortal>(json);
        }
        catch
        {
            return null;
        }
    }
}
