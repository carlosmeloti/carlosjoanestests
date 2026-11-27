using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;

namespace AcaiPos.Domain.Tests;

public class ComissaoTests
{
    [Fact]
    public void Comissao_Da_Venda_Congela_O_Valor_Sobre_O_Total()
    {
        var category = Category.Create("Bowls");
        var product = Product.Create("Açaí 500ml", "ACAI-500", [category.Id], 100m);
        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "T20260101-0008");

        sale.AddItem(product, 1);
        sale.ApplyDiscount(10m);
        sale.DefinirAtendente(Guid.NewGuid(), "Ana");
        sale.RegistrarComissao(10m);

        Assert.Equal(9m, sale.Comissao);

        sale.AddPayment(FormaPagamento.IdPix, "PIX", false, 90m);
        sale.Complete();

        Assert.Equal(9m, sale.Comissao);
        Assert.Throws<DomainException>(() => sale.RegistrarComissao(20m));
    }

    [Fact]
    public void Venda_Sem_Atendente_Nao_Gera_Comissao()
    {
        var category = Category.Create("Bowls");
        var product = Product.Create("Açaí 500ml", "ACAI-500", [category.Id], 100m);
        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "T20260101-0009");

        sale.AddItem(product, 1);
        sale.RegistrarComissao(10m);

        Assert.Equal(0m, sale.Comissao);

        sale.DefinirAtendente(Guid.NewGuid(), "Ana");
        sale.RegistrarComissao(10m);
        sale.LimparAtendente();

        Assert.Null(sale.VendedorId);
        Assert.Equal(0m, sale.Comissao);
    }

    [Fact]
    public void Taxa_De_Comissao_Fora_De_0_A_100_Eh_Recusada()
    {
        var vendedor = Vendedor.Criar("Ana", null, null, null, null);

        Assert.Throws<DomainException>(() => vendedor.DefinirComissao(-0.01m));
        Assert.Throws<DomainException>(() => vendedor.DefinirComissao(100.01m));
        Assert.Throws<DomainException>(() =>
        {
            var category = Category.Create("Bowls");
            var product = Product.Create("Açaí 500ml", "ACAI-500", [category.Id], 10m);
            var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "T20260101-0010");
            sale.AddItem(product, 1);
            sale.DefinirAtendente(Guid.NewGuid(), "Ana");
            sale.RegistrarComissao(101m);
        });

        vendedor.DefinirComissao(0m);
        Assert.Equal(0m, vendedor.Comissao);
        vendedor.DefinirComissao(100m);
        Assert.Equal(100m, vendedor.Comissao);
        vendedor.DefinirComissao(12.5m);
        Assert.Equal(12.5m, vendedor.Comissao);
    }
}
