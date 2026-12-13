using Simnac.Core.Models;

namespace Simnac.Tests;

public sealed class CnpjNormalizerTests
{
    [Fact]
    public void Normalizar_DevePreservarZerosAEsquerdaERemoverPontuacao()
    {
        string resultado = CnpjNormalizer.Normalizar("00.123.456/0001-99");

        Assert.Equal("00123456000199", resultado);
        Assert.True(CnpjNormalizer.PossuiFormatoValido(resultado));
    }

    [Fact]
    public void ExtrairCnpjBasico_DeveRetornarOitoPrimeirosCaracteresComZeros()
    {
        string basico = CnpjNormalizer.ExtrairCnpjBasico("00.098.765/0001-10");

        Assert.Equal("00098765", basico);
    }

    [Fact]
    public void Normalizar_DeveSuportarPadraoCnpjAlfanumerico()
    {
        string resultado = CnpjNormalizer.Normalizar("12.abc.345/0001-99");

        Assert.Equal("12ABC345000199", resultado);
        Assert.Equal("12ABC345", CnpjNormalizer.ExtrairCnpjBasico(resultado));
        Assert.True(CnpjNormalizer.PossuiFormatoValido(resultado));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    public void PossuiFormatoValido_DeveRetornarFalsoParaValoresInvalidos(string? entrada)
    {
        Assert.False(CnpjNormalizer.PossuiFormatoValido(entrada));
    }
}
