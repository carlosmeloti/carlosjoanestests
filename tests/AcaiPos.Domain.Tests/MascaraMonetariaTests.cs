using AcaiPos.Application.Formatting;

namespace AcaiPos.Domain.Tests;

public class MascaraMonetariaTests
{
    [Fact]
    public void Digits_Shift_In_From_The_Right_And_Group_Thousands()
    {
        var texto = string.Empty;
        var substituir = true;
        foreach (var digito in "150000")
        {
            texto = MascaraMonetaria.AcrescentarDigito(texto, digito, substituir);
            substituir = false;
        }

        Assert.Equal("1.500,00", texto);
    }

    [Fact]
    public void First_Digits_Fill_Cents()
    {
        var texto = MascaraMonetaria.AcrescentarDigito("", '1', substituir: true);
        texto = MascaraMonetaria.AcrescentarDigito(texto, '5', substituir: false);

        Assert.Equal("0,15", texto);
    }

    [Fact]
    public void Backspace_Removes_The_Last_Digit()
    {
        var texto = MascaraMonetaria.Apagar("1.500,00", substituir: false, permiteVazio: false);

        Assert.Equal("150,00", texto);
    }

    [Fact]
    public void Replacing_The_Whole_Selection_Starts_Over()
    {
        var texto = MascaraMonetaria.AcrescentarDigito("50,00", '1', substituir: true);

        Assert.Equal("0,01", texto);
    }

    [Fact]
    public void Backspace_On_Optional_Field_Clears_When_Value_Reaches_Zero()
    {
        var umCentavo = MascaraMonetaria.Apagar("0,01", substituir: false, permiteVazio: true);
        var selecionado = MascaraMonetaria.Apagar("12,00", substituir: true, permiteVazio: true);

        Assert.Equal(string.Empty, umCentavo);
        Assert.Equal(string.Empty, selecionado);
    }

    [Fact]
    public void Backspace_On_Required_Field_Stops_At_Zero()
    {
        var texto = MascaraMonetaria.Apagar("0,01", substituir: false, permiteVazio: false);

        Assert.Equal("0,00", texto);
        Assert.Equal("0,00", MascaraMonetaria.Apagar(texto, substituir: false, permiteVazio: false));
    }

    [Fact]
    public void Fourteenth_Digit_Is_Discarded()
    {
        var treze = new string('9', MascaraMonetaria.MaxDigitos);
        var cheio = MascaraMonetaria.AcrescentarDigito(string.Empty, treze[0], substituir: true);
        foreach (var digito in treze[1..])
            cheio = MascaraMonetaria.AcrescentarDigito(cheio, digito, substituir: false);

        var extra = MascaraMonetaria.AcrescentarDigito(cheio, '1', substituir: false);

        Assert.Equal("99.999.999.999,99", cheio);
        Assert.Equal(cheio, extra);
    }

    [Theory]
    [InlineData("1.234,56", "1.234,56")]
    [InlineData("1234.56", "1.234,56")]
    [InlineData("123456", "1.234,56")]
    [InlineData("R$ 1.234,56", "1.234,56")]
    public void Paste_Accepts_Brazilian_Invariant_And_Raw_Cents(string colado, string esperado)
    {
        Assert.Equal(esperado, MascaraMonetaria.Colar(colado, permiteVazio: false));
    }

    [Fact]
    public void Paste_Of_Only_Digits_Keeps_The_Last_Thirteen()
    {
        var texto = MascaraMonetaria.Colar("991234567890123", permiteVazio: false);

        Assert.Equal("12.345.678.901,23", texto);
    }

    [Fact]
    public void Invalid_Paste_Is_Ignored()
    {
        Assert.Null(MascaraMonetaria.Colar("abc", permiteVazio: false));
    }

    [Fact]
    public void Brazilian_Thousands_Parse_Before_The_Invariant_Culture()
    {
        Assert.True(MascaraMonetaria.TentarInterpretar("1.234,56", out var valor));
        Assert.Equal(1234.56m, valor);
    }

    [Fact]
    public void Format_Uses_Comma_Decimals_And_Dot_Thousands()
    {
        Assert.Equal("1.500,00", MascaraMonetaria.Formatar(1500m));
        Assert.Equal("0,01", MascaraMonetaria.Formatar(0.01m));
    }
}
