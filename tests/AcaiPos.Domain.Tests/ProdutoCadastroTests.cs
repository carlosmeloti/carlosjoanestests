using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;

namespace AcaiPos.Domain.Tests;

public class ProdutoCadastroTests
{
    [Fact]
    public void Produto_Grava_So_Com_Nome_E_Preco()
    {
        var produto = Product.Create("Açaí", null, [], 12.5m);

        Assert.Equal("Açaí", produto.Name);
        Assert.Equal(string.Empty, produto.Sku);
        Assert.Equal(12.5m, produto.SalePrice);
        Assert.Empty(produto.CategoryIds);
        Assert.Equal(string.Empty, produto.Ncm);
    }

    [Fact]
    public void Nome_Curto_E_Preco_Zerado_Sao_Recusados()
    {
        var nome = Assert.Throws<DomainException>(() => Product.Create("Aç", "SKU", [], 10m));
        var preco = Assert.Throws<DomainException>(() => Product.Create("Açaí", "SKU", [], 0m));

        Assert.Equal("Nome do produto deve ter ao menos 3 caracteres.", nome.Message);
        Assert.Equal("Informe o preço de venda.", preco.Message);
    }
}
