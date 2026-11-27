using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public sealed class VinculoProdutoFornecedor : Entity
{
    public Guid FornecedorId { get; private set; }
    public string CodigoFornecedor { get; private set; } = string.Empty;
    public Guid ProductId { get; private set; }

    private VinculoProdutoFornecedor()
    {
    }

    public static VinculoProdutoFornecedor Criar(Guid fornecedorId, string codigoFornecedor, Guid productId)
    {
        var codigo = (codigoFornecedor ?? string.Empty).Trim();
        if (fornecedorId == Guid.Empty || productId == Guid.Empty || codigo.Length == 0)
            throw new DomainException("Vínculo do fornecedor é obrigatório.");
        if (codigo.Length > 60)
            throw new DomainException("Código do fornecedor aceita até 60 caracteres.");

        return new VinculoProdutoFornecedor
        {
            FornecedorId = fornecedorId,
            CodigoFornecedor = codigo,
            ProductId = productId
        };
    }

    public void Apontar(Guid productId)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Produto do vínculo é obrigatório.");
        ProductId = productId;
    }
}
