using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public sealed class SaldoLoja
{
    public Guid ProductId { get; private set; }
    public Guid LojaId { get; private set; }
    public decimal Quantity { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private SaldoLoja()
    {
    }

    public static SaldoLoja Criar(Guid productId, Guid lojaId, decimal quantity, DateTime updatedAt)
    {
        if (productId == Guid.Empty || lojaId == Guid.Empty)
            throw new DomainException("Produto e loja do saldo são obrigatórios.");
        if (quantity < 0)
            throw new DomainException("Estoque não pode ser negativo.");

        return new SaldoLoja
        {
            ProductId = productId,
            LojaId = lojaId,
            Quantity = quantity,
            UpdatedAt = updatedAt
        };
    }

    public void Definir(decimal quantity, DateTime updatedAt)
    {
        if (quantity < 0)
            throw new DomainException("Estoque não pode ser negativo.");

        Quantity = quantity;
        UpdatedAt = updatedAt;
    }

    public void Somar(decimal delta, DateTime updatedAt)
    {
        Quantity += delta;
        UpdatedAt = updatedAt;
    }
}
