using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Fiscal;

namespace AcaiPos.Domain.Tests;

public class GeradorEanTests
{
    [Fact]
    public void Digito_Confere_Com_Gtin_Conhecido()
    {
        Assert.Equal('7', GeradorEan.Digito("789100031550"));
        Assert.Equal('1', GeradorEan.Digito("400638133393"));
        Assert.Equal('4', GeradorEan.Digito("9638507"));
    }

    [Fact]
    public void Ean13_Interno_Comeca_Em_20_E_Ean8_Em_2()
    {
        var ean13 = GeradorEan.Montar(GeradorEan.Ean13, 0);
        var ean8 = GeradorEan.Montar(GeradorEan.Ean8, 0);

        Assert.Equal(13, ean13.Length);
        Assert.StartsWith("20", ean13);
        Assert.True(GeradorEan.EhInterno(ean13));
        Assert.Equal(8, ean8.Length);
        Assert.StartsWith("2", ean8);
        Assert.True(GeradorEan.EhInterno(ean8));
        Assert.False(GeradorEan.EhInterno("7891000315507"));
        Assert.False(GeradorEan.EhInterno(ean13[..12] + "0"));
        Assert.False(GeradorEan.EhInterno(null));
    }

    [Fact]
    public void Faixa_Esgotada_E_Tipo_Invalido_Sao_Recusados()
    {
        var ean13 = Assert.Throws<DomainException>(() => GeradorEan.Montar(GeradorEan.Ean13, 10_000_000_000L));
        Assert.Equal("A faixa de EAN-13 interno esgotou.", ean13.Message);
        var ean8 = Assert.Throws<DomainException>(() => GeradorEan.Montar(GeradorEan.Ean8, 1_000_000L));
        Assert.Equal("A faixa de EAN-8 interno esgotou.", ean8.Message);
        var tipo = Assert.Throws<DomainException>(() => GeradorEan.Montar(12, 0));
        Assert.Equal("O tipo de EAN deve ser 8 ou 13.", tipo.Message);
    }

    [Fact]
    public void Empresa_Reserva_Em_Sequencia_E_Loja_So_Aceita_8_Ou_13()
    {
        var empresa = Empresa.Criar("Açaí");
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean13, 0), empresa.ReservarEan(GeradorEan.Ean13));
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean13, 1), empresa.ReservarEan(GeradorEan.Ean13));
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean8, 0), empresa.ReservarEan(GeradorEan.Ean8));

        var loja = Store.Create("CENTRO", "Centro");
        Assert.Equal(13, loja.EanPadrao);
        loja.DefinirEanPadrao(8);
        Assert.Equal(8, loja.EanPadrao);
        var recusa = Assert.Throws<DomainException>(() => loja.DefinirEanPadrao(12));
        Assert.Equal("O EAN padrão deve ser 8 ou 13.", recusa.Message);
    }
}
