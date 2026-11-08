using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class StockMovement : AuditableEntity
{
    public const string MotivoZeragem = "Zeragem de saldo negativo";

    public Guid ProductId { get; private set; }
    public Guid? SaleId { get; private set; }
    public Guid? OperatorId { get; private set; }
    public StockMovementType Type { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal PreviousQuantity { get; private set; }
    public decimal ResultingQuantity { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? Observacao { get; private set; }
    public Guid? OperacaoId { get; private set; }
    public Guid? MovimentoManualId { get; private set; }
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
        Guid? operatorId = null,
        string? observacao = null,
        Guid? operacaoId = null)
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
            Observacao = NormalizarObservacao(observacao),
            OperacaoId = NormalizarId(operacaoId),
            OccurredAt = DateTime.UtcNow
        };
    }

    public void LigarMovimentoManual(Guid movimentoManualId)
    {
        if (movimentoManualId == Guid.Empty)
            throw new DomainException("Movimento manual é obrigatório.");

        MovimentoManualId = movimentoManualId;
        MarkUpdated();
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
        DateTime? deletedAt,
        string? observacao = null,
        Guid? operacaoId = null,
        Guid? movimentoManualId = null)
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
            deletedAt,
            observacao,
            operacaoId,
            movimentoManualId);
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
        DateTime? deletedAt,
        string? observacao = null,
        Guid? operacaoId = null,
        Guid? movimentoManualId = null)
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
            deletedAt,
            observacao,
            operacaoId,
            movimentoManualId);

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
        DateTime? deletedAt,
        string? observacao,
        Guid? operacaoId,
        Guid? movimentoManualId)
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
        Observacao = NormalizarObservacao(observacao);
        OperacaoId = NormalizarId(operacaoId);
        MovimentoManualId = NormalizarId(movimentoManualId);
        OccurredAt = occurredAt;
        RestaurarTrilha(createdAt, updatedAt, deletedAt, SyncStatus.Synced);
    }

    public void ReapontarOperador(Guid de, Guid para)
    {
        if (de != Guid.Empty && para != Guid.Empty && de != para && OperatorId == de)
            OperatorId = para;
    }

    private static string? NormalizarObservacao(string? observacao)
    {
        if (string.IsNullOrWhiteSpace(observacao))
            return null;

        var texto = observacao.Trim();
        if (texto.Length > 250)
            throw new DomainException("Detalhes aceitam até 250 caracteres.");

        return texto;
    }

    private static Guid? NormalizarId(Guid? id) => id is null || id == Guid.Empty ? null : id;
}
