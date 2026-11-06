using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class Orcamento : Entity
{
    public Guid LojaId { get; private set; }
    public SituacaoOrcamento Situacao { get; private set; }
    public Guid? ClienteId { get; private set; }
    public string? ClienteNome { get; private set; }
    public Guid? VendedorId { get; private set; }
    public string? VendedorNome { get; private set; }
    public Guid? FormaPagamentoId { get; private set; }
    public string? FormaPagamentoDescricao { get; private set; }
    public DateTime CriadoEm { get; private set; }

    private readonly List<OrcamentoItem> _itens = [];
    public IReadOnlyCollection<OrcamentoItem> Itens => _itens.AsReadOnly();

    private Orcamento()
    {
    }

    public static Orcamento Criar(
        Guid lojaId,
        Guid? clienteId,
        string? clienteNome,
        Guid? vendedorId,
        string? vendedorNome,
        IReadOnlyCollection<OrcamentoItem> itens,
        Guid? id = null,
        Guid? formaPagamentoId = null,
        string? formaPagamentoDescricao = null)
    {
        if (lojaId == Guid.Empty)
            throw new DomainException("Loja do orçamento é obrigatória.");
        if (itens.Count == 0)
            throw new DomainException("Orçamento exige itens.");

        var orcamento = new Orcamento
        {
            LojaId = lojaId,
            Situacao = SituacaoOrcamento.Aberto,
            ClienteId = clienteId == Guid.Empty ? null : clienteId,
            ClienteNome = Nome(clienteNome),
            VendedorId = vendedorId == Guid.Empty ? null : vendedorId,
            VendedorNome = Nome(vendedorNome),
            CriadoEm = DateTime.UtcNow
        };
        orcamento.DefinirForma(formaPagamentoId, formaPagamentoDescricao);
        if (id is Guid informado && informado != Guid.Empty)
            orcamento.AdotarId(informado);
        foreach (var item in itens)
            item.Vincular(orcamento.Id);
        orcamento._itens.AddRange(itens);
        return orcamento;
    }

    public void Substituir(
        Guid? clienteId,
        string? clienteNome,
        Guid? vendedorId,
        string? vendedorNome,
        Guid? formaPagamentoId,
        string? formaPagamentoDescricao,
        IReadOnlyCollection<OrcamentoItem> itens)
    {
        ExigirAberto();
        if (itens.Count == 0)
            throw new DomainException("Orçamento exige itens.");

        ClienteId = clienteId == Guid.Empty ? null : clienteId;
        ClienteNome = Nome(clienteNome);
        VendedorId = vendedorId == Guid.Empty ? null : vendedorId;
        VendedorNome = Nome(vendedorNome);
        DefinirForma(formaPagamentoId, formaPagamentoDescricao);
        _itens.Clear();
        foreach (var item in itens)
        {
            item.Vincular(Id);
            _itens.Add(item);
        }
    }

    public void Assumir()
    {
        if (Situacao == SituacaoOrcamento.Efetivado)
            throw new DomainException("Orçamento já foi efetivado.");
        if (Situacao == SituacaoOrcamento.Assumido)
            throw new DomainException("Orçamento já foi assumido.");

        Situacao = SituacaoOrcamento.Assumido;
    }

    public void Liberar()
    {
        if (Situacao == SituacaoOrcamento.Efetivado)
            throw new DomainException("Orçamento já foi efetivado.");
        if (Situacao != SituacaoOrcamento.Assumido)
            throw new DomainException("Orçamento não está assumido.");

        Situacao = SituacaoOrcamento.Aberto;
    }

    public void Efetivar()
    {
        if (Situacao == SituacaoOrcamento.Efetivado)
            throw new DomainException("Orçamento já foi efetivado.");
        if (Situacao != SituacaoOrcamento.Assumido)
            throw new DomainException("Orçamento ainda não foi assumido.");

        Situacao = SituacaoOrcamento.Efetivado;
    }

    private void DefinirForma(Guid? formaPagamentoId, string? formaPagamentoDescricao)
    {
        if (formaPagamentoId is null || formaPagamentoId == Guid.Empty)
        {
            FormaPagamentoId = null;
            FormaPagamentoDescricao = null;
            return;
        }

        FormaPagamentoId = formaPagamentoId;
        FormaPagamentoDescricao = Nome(formaPagamentoDescricao);
    }

    private void ExigirAberto()
    {
        if (Situacao == SituacaoOrcamento.Aberto)
            return;

        throw new DomainException(Situacao == SituacaoOrcamento.Efetivado
            ? "Orçamento já foi efetivado."
            : "Orçamento já foi assumido.");
    }

    private static string? Nome(string? nome)
        => string.IsNullOrWhiteSpace(nome) ? null : nome.Trim();
}

public class OrcamentoItem : Entity
{
    public Guid OrcamentoId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public string ProductSku { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal DiscountAmount { get; private set; }

    private OrcamentoItem()
    {
    }

    public static OrcamentoItem Criar(
        Guid productId,
        string productName,
        string productSku,
        decimal quantity,
        decimal unitPrice,
        decimal discountAmount = 0)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Produto do orçamento é obrigatório.");
        if (string.IsNullOrWhiteSpace(productName))
            throw new DomainException("Nome do item é obrigatório.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");
        if (unitPrice < 0)
            throw new DomainException("Preço do item não pode ser negativo.");

        unitPrice = decimal.Round(unitPrice, 2);
        discountAmount = decimal.Round(discountAmount, 2);
        if (discountAmount < 0)
            throw new DomainException("Desconto do item não pode ser negativo.");
        if (discountAmount > decimal.Round(quantity * unitPrice, 2))
            throw new DomainException("Desconto do item não pode passar do valor da linha.");

        return new OrcamentoItem
        {
            ProductId = productId,
            ProductName = productName.Trim(),
            ProductSku = string.IsNullOrWhiteSpace(productSku) ? string.Empty : productSku.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            DiscountAmount = discountAmount
        };
    }

    internal void Vincular(Guid orcamentoId) => OrcamentoId = orcamentoId;
}
