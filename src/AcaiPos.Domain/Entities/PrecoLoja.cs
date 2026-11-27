using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public sealed class PrecoLoja
{
    public Guid ProductId { get; private set; }
    public Guid LojaId { get; private set; }
    public decimal SalePrice { get; private set; }
    public decimal? CostPrice { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private PrecoLoja()
    {
    }

    public static PrecoLoja Criar(Guid productId, Guid lojaId, decimal salePrice, decimal? costPrice, DateTime updatedAt)
    {
        var preco = new PrecoLoja { ProductId = productId, LojaId = lojaId };
        preco.Definir(salePrice, costPrice, updatedAt);
        return preco;
    }

    public void Definir(decimal salePrice, decimal? costPrice, DateTime updatedAt)
    {
        if (productIdVazio())
            throw new DomainException("Produto e loja do preço são obrigatórios.");
        if (salePrice <= 0)
            throw new DomainException("Informe o preço de venda.");

        SalePrice = decimal.Round(salePrice, 2);
        CostPrice = costPrice.HasValue ? decimal.Round(costPrice.Value, 2) : null;
        UpdatedAt = updatedAt;
    }

    private bool productIdVazio() => ProductId == Guid.Empty || LojaId == Guid.Empty;
}
