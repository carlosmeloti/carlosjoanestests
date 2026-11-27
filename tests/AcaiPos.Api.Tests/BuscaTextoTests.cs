using AcaiPos.Application;

namespace AcaiPos.Api.Tests;

public class BuscaTextoTests
{
    [Theory]
    [InlineData("Açaí 300ml", "aca", true)]
    [InlineData("Calça", "calca", true)]
    [InlineData("Paçoca", "PACO", true)]
    [InlineData("Açaí 300ml", "calca", false)]
    [InlineData(null, "aca", false)]
    public void Ignora_Maiusculas_E_Acentos(string? texto, string termo, bool esperado)
        => Assert.Equal(esperado, BuscaTexto.Contem(texto, termo));
}
