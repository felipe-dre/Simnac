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
}
