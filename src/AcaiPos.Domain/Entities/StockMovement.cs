using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class StockMovement : AuditableEntity
{
    public Guid ProductId { get; private set; }
    public Guid? SaleId { get; private set; }
    public Guid? OperatorId { get; private set; }
    public StockMovementType Type { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal PreviousQuantity { get; private set; }
    public decimal ResultingQuantity { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime OccurredAt { get; private set; }

    public Product? Product { get; private set; }

    private StockMovement()
    {
    }

    public static StockMovement Create(
        Product product,
        StockMovementType type,
        decimal quantityDelta,
        string reason,
        Guid? saleId = null,
        Guid? operatorId = null)
    {
        if (quantityDelta == 0)
            throw new DomainException("Quantidade da movimentação não pode ser zero.");

        var previous = product.StockQuantity;
        product.AdjustStock(quantityDelta);

        return new StockMovement
        {
            ProductId = product.Id,
            SaleId = saleId,
            OperatorId = operatorId,
            Type = type,
            Quantity = quantityDelta,
            PreviousQuantity = previous,
            ResultingQuantity = product.StockQuantity,
            Reason = reason.Trim(),
            OccurredAt = DateTime.UtcNow
        };
    }

    public static StockMovement Restaurar(
        Guid id,
        Guid productId,
        Guid? saleId,
        Guid? operatorId,
        StockMovementType type,
        decimal quantity,
        decimal previousQuantity,
        decimal resultingQuantity,
        string reason,
        DateTime occurredAt,
        DateTime createdAt,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        var movement = new StockMovement();
        movement.DefinirId(id);
        movement.AtribuirEspelho(
            productId,
            saleId,
            operatorId,
            type,
            quantity,
            previousQuantity,
            resultingQuantity,
            reason,
            occurredAt,
            createdAt,
            updatedAt,
            deletedAt);
        return movement;
    }

    public void AplicarEspelho(
        Guid productId,
        Guid? saleId,
        Guid? operatorId,
        StockMovementType type,
        decimal quantity,
        decimal previousQuantity,
        decimal resultingQuantity,
        string reason,
        DateTime occurredAt,
        DateTime createdAt,
        DateTime updatedAt,
        DateTime? deletedAt)
        => AtribuirEspelho(
            productId,
            saleId,
            operatorId,
            type,
            quantity,
            previousQuantity,
            resultingQuantity,
            reason,
            occurredAt,
            createdAt,
            updatedAt,
            deletedAt);

    private void AtribuirEspelho(
        Guid productId,
        Guid? saleId,
        Guid? operatorId,
        StockMovementType type,
        decimal quantity,
        decimal previousQuantity,
        decimal resultingQuantity,
        string reason,
        DateTime occurredAt,
        DateTime createdAt,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Produto é obrigatório.");
        if (quantity == 0)
            throw new DomainException("Quantidade da movimentação não pode ser zero.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo da movimentação é obrigatório.");

        ProductId = productId;
        SaleId = saleId;
        OperatorId = operatorId;
        Type = type;
        Quantity = quantity;
        PreviousQuantity = previousQuantity;
        ResultingQuantity = resultingQuantity;
        Reason = reason.Trim();
        OccurredAt = occurredAt;
        RestaurarTrilha(createdAt, updatedAt, deletedAt, SyncStatus.Synced);
    }

    public void ReapontarOperador(Guid de, Guid para)
    {
        if (de != Guid.Empty && para != Guid.Empty && de != para && OperatorId == de)
            OperatorId = para;
    }
}
