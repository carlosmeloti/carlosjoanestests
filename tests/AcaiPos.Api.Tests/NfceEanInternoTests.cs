using AcaiPos.Domain.Fiscal;
using NfeCliente;

namespace AcaiPos.Api.Tests;

public class NfceEanInternoTests
{
    [Fact]
    public void Codigo_Interno_Sai_Como_Sem_Gtin_E_Gtin_Real_Permanece()
    {
        var interno13 = GeradorEan.Montar(GeradorEan.Ean13, 0);
        var interno8 = GeradorEan.Montar(GeradorEan.Ean8, 0);
        const string gtin = "7891000315507";
        var nota = NfceDocumento.GerarXml(Pedido(interno13, gtin, interno8));
        var eans = nota.GetElementsByTagName("cEAN");
        var tributaveis = nota.GetElementsByTagName("cEANTrib");

        Assert.Equal(3, eans.Count);
        Assert.Equal("SEM GTIN", eans[0]!.InnerText);
        Assert.Equal(gtin, eans[1]!.InnerText);
        Assert.Equal("SEM GTIN", eans[2]!.InnerText);
        Assert.Equal(3, tributaveis.Count);
        Assert.Equal("SEM GTIN", tributaveis[0]!.InnerText);
        Assert.Equal(gtin, tributaveis[1]!.InnerText);
        Assert.Equal("SEM GTIN", tributaveis[2]!.InnerText);
    }

    private static PedidoNfce Pedido(string interno13, string gtin, string interno8)
    {
        var emitente = new EmitentePedido(
            "Loja Centro",
            "Loja Centro",
            "11444777000161",
            "123456789",
            1,
            "Rua do Porto",
            "10",
            "Centro",
            3550308,
            "Sao Paulo",
            "01001000",
            null);
        ItemPedidoNfce Item(string codigo, string barras) => new(
            codigo,
            "Acai",
            barras,
            "20079990",
            null,
            "5102",
            0,
            "102",
            "49",
            "49",
            "000",
            "000001",
            "UN",
            1,
            10m,
            0,
            0);

        return new PedidoNfce(
            emitente,
            new DadosEmitente("SP", true, "certificado.pfx", "senha"),
            1,
            1,
            new DateTimeOffset(2025, 6, 1, 12, 0, 0, TimeSpan.FromHours(-3)),
            null,
            [Item("INT13", interno13), Item("REAL", gtin), Item("INT8", interno8)],
            [new PagamentoPedidoNfce("01", 30m, "Dinheiro")],
            0,
            false,
            null);
    }
}
