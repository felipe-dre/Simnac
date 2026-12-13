namespace Simnac.Core.Models;

/// <summary>
/// Configuração personalizável das colunas incluídas nas planilhas Excel (.xlsx) e CSV exportadas pelo Simnac.
/// Permite ao usuário contábil escolher exatamente quais informações deseja no relatório final.
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class ExportacaoColunasConfig
{
    // Identificação
    public bool IncluirCnpjCompleto { get; set; } = true;
    public bool IncluirCnpjBasico { get; set; } = true;
    public bool IncluirRazaoSocial { get; set; } = true;

    // Situação Atual
    public bool IncluirSituacaoSimples { get; set; } = true;
    public bool IncluirSituacaoSimei { get; set; } = true;
    public bool IncluirResumoIbsCbs { get; set; } = true;
    public bool IncluirSituacaoIbs { get; set; } = true;
    public bool IncluirSituacaoCbs { get; set; } = true;

    // Mais Informações (Períodos Anteriores e Eventos Futuros)
    public bool IncluirPeriodosAnterioresSimples { get; set; } = true;
    public bool IncluirPeriodosAnterioresSimei { get; set; } = false;
    public bool IncluirPeriodosAnterioresIbsCbs { get; set; } = true;
    public bool IncluirEventosFuturosSimples { get; set; } = true;
    public bool IncluirEventosFuturosSimei { get; set; } = false;
    public bool IncluirEventosFuturosIbsCbs { get; set; } = true;
    public bool IncluirPeriodosMeiTac { get; set; } = false;

    // Controle e Auditoria
    public bool IncluirOrigemOuSituacao { get; set; } = true;
    public bool IncluirObservacao { get; set; } = true;
    public bool IncluirDataAtualizacao { get; set; } = true;

    public static ExportacaoColunasConfig CriarPadraoEssencial() => new()
    {
        IncluirCnpjCompleto = true,
        IncluirCnpjBasico = false,
        IncluirRazaoSocial = true,
        IncluirSituacaoSimples = true,
        IncluirSituacaoSimei = true,
        IncluirResumoIbsCbs = true,
        IncluirSituacaoIbs = true,
        IncluirSituacaoCbs = true,
        IncluirPeriodosAnterioresSimples = false,
        IncluirPeriodosAnterioresSimei = false,
        IncluirPeriodosAnterioresIbsCbs = false,
        IncluirEventosFuturosSimples = false,
        IncluirEventosFuturosSimei = false,
        IncluirEventosFuturosIbsCbs = false,
        IncluirPeriodosMeiTac = false,
        IncluirOrigemOuSituacao = true,
        IncluirObservacao = false,
        IncluirDataAtualizacao = true
    };

    public static ExportacaoColunasConfig CriarCompleto() => new()
    {
        IncluirCnpjCompleto = true,
        IncluirCnpjBasico = true,
        IncluirRazaoSocial = true,
        IncluirSituacaoSimples = true,
        IncluirSituacaoSimei = true,
        IncluirResumoIbsCbs = true,
        IncluirSituacaoIbs = true,
        IncluirSituacaoCbs = true,
        IncluirPeriodosAnterioresSimples = true,
        IncluirPeriodosAnterioresSimei = true,
        IncluirPeriodosAnterioresIbsCbs = true,
        IncluirEventosFuturosSimples = true,
        IncluirEventosFuturosSimei = true,
        IncluirEventosFuturosIbsCbs = true,
        IncluirPeriodosMeiTac = true,
        IncluirOrigemOuSituacao = true,
        IncluirObservacao = true,
        IncluirDataAtualizacao = true
    };
}
