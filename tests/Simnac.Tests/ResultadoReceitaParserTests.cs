using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.Tests;

public sealed class ResultadoReceitaParserTests
{
    private readonly ResultadoReceitaParser _parser = new();

    [Fact]
    public void Interpretar_OptanteComRegimeRegularIbsCbs_DeveClassificarCorretamente()
    {
        const string textoPortal = """
Nome Empresarial: ALPHA INDUSTRIA E COMERCIO LTDA
Situação no Simples Nacional: Optante pelo Simples Nacional desde 01/01/2018
Situação no SIMEI: NÃO enquadrado no SIMEI
Opção IBS/CBS: Optante pelo Regime Regular de apuração do IBS e da CBS
""";

        var resultado = _parser.Interpretar("00.123.456/0001-99", textoPortal);

        Assert.Equal("00123456000199", resultado.CnpjCompleto);
        Assert.Equal(StatusSimplesNacional.OptanteSimples, resultado.StatusSimples);
        Assert.Equal(StatusRegimeIbsCbs.RegimeRegular, resultado.StatusIbsCbs);
        Assert.Equal("ALPHA INDUSTRIA E COMERCIO LTDA", resultado.RazaoSocialDetectada);
    }

    [Fact]
    public void Interpretar_NaoOptante_DeveMarcarIbsCbsComoNaoAplicavel()
    {
        const string textoPortal = """
Nome Empresarial: BETA HOLDING SA
Situação no Simples Nacional: NÃO optante pelo Simples Nacional
""";

        var resultado = _parser.Interpretar("11222333000144", textoPortal);

        Assert.Equal(StatusSimplesNacional.NaoOptante, resultado.StatusSimples);
        Assert.Equal(StatusRegimeIbsCbs.NaoAplicavel, resultado.StatusIbsCbs);
    }

    [Fact]
    public void Interpretar_EnquadradoNoSimei_DeveClassificarComoMei()
    {
        const string textoPortal = """
Situação no Simples Nacional: Optante pelo Simples Nacional
Situação no SIMEI: Enquadrado no SIMEI
""";

        var resultado = _parser.Interpretar("22333444000155", textoPortal);

        Assert.Equal(StatusSimplesNacional.Mei, resultado.StatusSimples);
        Assert.Equal(StatusRegimeIbsCbs.NaoAplicavel, resultado.StatusIbsCbs);
    }

    [Fact]
    public void Interpretar_LayoutRealReceitaComMaisInformacoes_DeveExtrairTodosOsBlocosSemFalsoPositivoIbsCbs()
    {
        const string textoRealPortal = """
Data da consulta: 13/12/2026 13:14:18
Identificação do Contribuinte - CNPJ Matriz
CNPJ: 07.392.253/0001-05
Nome Empresarial: LINDOLFO DO ESPIRITO SANTO E CIA LTDA
Situação Atual
Situação no Simples Nacional: Optante pelo Simples Nacional desde 01/01/2022
Situação no SIMEI: NÃO enquadrado no SIMEI
Situação no Regime Regular do IBS: Não optante
Situação no Regime Regular da CBS: Não optante
Períodos Anteriores
Opções pelo Simples Nacional em Períodos Anteriores:
Data Inicial   Data Final   Detalhamento
01/07/2007   23/04/2021   Excluída por Ato Administrativo praticado pela Receita Federal do Brasil
Enquadramentos no SIMEI em Períodos Anteriores: Não Existem
Opções pelo Regime Regular IBS/CBS em Períodos Anteriores: Não Existem
Eventos Futuros (Regime Regular IBS/CBS)
Não Existem
Eventos Futuros (Simples Nacional)
Não Existem
Eventos Futuros (SIMEI)
Não Existem
Informações de Períodos como MEI Transportador Autônomo de Cargas
Não Existem
""";

        var resultado = _parser.Interpretar("07.392.253/0001-05", textoRealPortal);

        Assert.Equal("07392253000105", resultado.CnpjCompleto);
        Assert.Equal("LINDOLFO DO ESPIRITO SANTO E CIA LTDA", resultado.RazaoSocialDetectada);
        Assert.Equal(StatusSimplesNacional.OptanteSimples, resultado.StatusSimples);
        // Mesmo citando "Regime Regular do IBS / CBS", ambos estão como "Não optante" -> RecolhimentoNoSimples!
        Assert.Equal(StatusRegimeIbsCbs.RecolhimentoNoSimples, resultado.StatusIbsCbs);

        Assert.NotNull(resultado.Detalhes);
        Assert.Equal("Optante pelo Simples Nacional desde 01/01/2022", resultado.Detalhes!.SituacaoSimplesTexto);
        Assert.Equal("NÃO enquadrado no SIMEI", resultado.Detalhes.SituacaoSimeiTexto);
        Assert.Equal("Não optante", resultado.Detalhes.SituacaoIbsTexto);
        Assert.Equal("Não optante", resultado.Detalhes.SituacaoCbsTexto);
        Assert.Contains("01/07/2007 | 23/04/2021 | Excluída por Ato Administrativo", resultado.Detalhes.PeriodosAnterioresSimples);
        Assert.Equal("Não Existem", resultado.Detalhes.PeriodosAnterioresSimei);
        Assert.Equal("Não Existem", resultado.Detalhes.PeriodosAnterioresIbsCbs);
        Assert.Equal("Não Existem", resultado.Detalhes.EventosFuturosIbsCbs);
        Assert.Equal("Não Existem", resultado.Detalhes.EventosFuturosSimples);
        Assert.Equal("Não Existem", resultado.Detalhes.EventosFuturosSimei);
        Assert.Equal("Não Existem", resultado.Detalhes.PeriodosMeiTac);
    }
}
