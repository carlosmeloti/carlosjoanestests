using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class Sale : AuditableEntity
{
    public Guid CashRegisterId { get; private set; }
    public Guid TerminalId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid OperatorId { get; private set; }
    public DateTime SoldAt { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal SurchargeAmount { get; private set; }
    public decimal Total { get; private set; }
    public decimal Comissao { get; private set; }
    public SaleStatus Status { get; private set; }
    public SaleOrigin Origin { get; private set; }
    public string? CancellationReason { get; private set; }
    public Guid? CancelledByOperatorId { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string TicketNumber { get; private set; } = string.Empty;
    public string? CpfConsumidor { get; private set; }
    public Guid? ClienteId { get; private set; }
    public string? ClienteNome { get; private set; }
    public Guid? VendedorId { get; private set; }
    public string? VendedorNome { get; private set; }
    public decimal CashbackValor { get; private set; }
    public Guid? CashbackReservaId { get; private set; }
    public TratamentoFiscalCashback? CashbackTratamento { get; private set; }

    public CashRegister? CashRegister { get; private set; }
    public User? Operator { get; private set; }

    private readonly List<SaleItem> _items = [];
    public IReadOnlyCollection<SaleItem> Items => _items.AsReadOnly();

    private readonly List<Payment> _payments = [];
    public IReadOnlyCollection<Payment> Payments => _payments.AsReadOnly();

    private Sale()
    {
    }

    public static Sale Create(
        Guid cashRegisterId,
        Guid terminalId,
        Guid storeId,
        Guid operatorId,
        string ticketNumber,
        SaleOrigin origin = SaleOrigin.Pos)
    {
        if (cashRegisterId == Guid.Empty)
            throw new DomainException("Caixa é obrigatório.");
        if (terminalId == Guid.Empty)
            throw new DomainException("Terminal é obrigatório.");
        if (storeId == Guid.Empty)
            throw new DomainException("Loja é obrigatória.");
        if (operatorId == Guid.Empty)
            throw new DomainException("Operador é obrigatório.");
        if (string.IsNullOrWhiteSpace(ticketNumber))
            throw new DomainException("Número do ticket é obrigatório.");

        return new Sale
        {
            CashRegisterId = cashRegisterId,
            TerminalId = terminalId,
            StoreId = storeId,
            OperatorId = operatorId,
            SoldAt = DateTime.UtcNow,
            Status = SaleStatus.Open,
            Origin = origin,
            TicketNumber = ticketNumber.Trim(),
            Subtotal = 0,
            DiscountAmount = 0,
            SurchargeAmount = 0,
            Total = 0
        };
    }

    public static Sale Restaurar(
        Guid id,
        Guid cashRegisterId,
        Guid terminalId,
        Guid storeId,
        Guid operatorId,
        DateTime soldAt,
        decimal subtotal,
        decimal discountAmount,
        decimal surchargeAmount,
        decimal total,
        SaleStatus status,
        SaleOrigin origin,
        string? cancellationReason,
        Guid? cancelledByOperatorId,
        DateTime? cancelledAt,
        string ticketNumber,
        string? cpfConsumidor,
        DateTime createdAt,
        DateTime updatedAt,
        IReadOnlyList<SaleItem> items,
        IReadOnlyList<Payment> payments,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        decimal comissao = 0,
        decimal cashbackValor = 0,
        Guid? cashbackReservaId = null,
        TratamentoFiscalCashback? cashbackTratamento = null)
    {
        var sale = new Sale();
        sale.DefinirId(id);
        sale.AtribuirEspelho(
            cashRegisterId,
            terminalId,
            storeId,
            operatorId,
            soldAt,
            subtotal,
            discountAmount,
            surchargeAmount,
            total,
            status,
            origin,
            cancellationReason,
            cancelledByOperatorId,
            cancelledAt,
            ticketNumber,
            cpfConsumidor,
            createdAt,
            updatedAt,
            clienteId,
            clienteNome,
            vendedorId,
            vendedorNome,
            comissao,
            cashbackValor,
            cashbackReservaId,
            cashbackTratamento);
        sale.SubstituirConteudo(items, payments);
        return sale;
    }

    public void AplicarEspelho(
        Guid cashRegisterId,
        Guid terminalId,
        Guid storeId,
        Guid operatorId,
        DateTime soldAt,
        decimal subtotal,
        decimal discountAmount,
        decimal surchargeAmount,
        decimal total,
        SaleStatus status,
        SaleOrigin origin,
        string? cancellationReason,
        Guid? cancelledByOperatorId,
        DateTime? cancelledAt,
        string ticketNumber,
        string? cpfConsumidor,
        DateTime createdAt,
        DateTime updatedAt,
        IReadOnlyList<SaleItem> items,
        IReadOnlyList<Payment> payments,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        decimal comissao = 0,
        decimal cashbackValor = 0,
        Guid? cashbackReservaId = null,
        TratamentoFiscalCashback? cashbackTratamento = null)
    {
        AtribuirEspelho(
            cashRegisterId,
            terminalId,
            storeId,
            operatorId,
            soldAt,
            subtotal,
            discountAmount,
            surchargeAmount,
            total,
            status,
            origin,
            cancellationReason,
            cancelledByOperatorId,
            cancelledAt,
            ticketNumber,
            cpfConsumidor,
            createdAt,
            updatedAt,
            clienteId,
            clienteNome,
            vendedorId,
            vendedorNome,
            comissao,
            cashbackValor,
            cashbackReservaId,
            cashbackTratamento);
        SubstituirConteudo(items, payments);
    }

    private void AtribuirEspelho(
        Guid cashRegisterId,
        Guid terminalId,
        Guid storeId,
        Guid operatorId,
        DateTime soldAt,
        decimal subtotal,
        decimal discountAmount,
        decimal surchargeAmount,
        decimal total,
        SaleStatus status,
        SaleOrigin origin,
        string? cancellationReason,
        Guid? cancelledByOperatorId,
        DateTime? cancelledAt,
        string ticketNumber,
        string? cpfConsumidor,
        DateTime createdAt,
        DateTime updatedAt,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        decimal comissao = 0,
        decimal cashbackValor = 0,
        Guid? cashbackReservaId = null,
        TratamentoFiscalCashback? cashbackTratamento = null)
    {
        if (cashRegisterId == Guid.Empty)
            throw new DomainException("Caixa é obrigatório.");
        if (terminalId == Guid.Empty)
            throw new DomainException("Terminal é obrigatório.");
        if (storeId == Guid.Empty)
            throw new DomainException("Loja é obrigatória.");
        if (operatorId == Guid.Empty)
            throw new DomainException("Operador é obrigatório.");
        if (status is not (SaleStatus.Completed or SaleStatus.Cancelled))
            throw new DomainException("Somente venda concluída ou cancelada entra no lote.");
        if (string.IsNullOrWhiteSpace(ticketNumber))
            throw new DomainException("Número do ticket é obrigatório.");
        if (status == SaleStatus.Cancelled && string.IsNullOrWhiteSpace(cancellationReason))
            throw new DomainException("Motivo do cancelamento é obrigatório.");

        CashRegisterId = cashRegisterId;
        TerminalId = terminalId;
        StoreId = storeId;
        OperatorId = operatorId;
        SoldAt = soldAt;
        Subtotal = decimal.Round(subtotal, 2);
        DiscountAmount = decimal.Round(discountAmount, 2);
        SurchargeAmount = decimal.Round(surchargeAmount, 2);
        Total = decimal.Round(total, 2);
        Status = status;
        Origin = origin;
        CancellationReason = string.IsNullOrWhiteSpace(cancellationReason) ? null : cancellationReason.Trim();
        CancelledByOperatorId = cancelledByOperatorId;
        CancelledAt = cancelledAt;
        TicketNumber = ticketNumber.Trim();
        CpfConsumidor = string.IsNullOrWhiteSpace(cpfConsumidor) ? null : cpfConsumidor.Trim();
        ClienteId = clienteId is Guid comprador && comprador != Guid.Empty ? comprador : null;
        ClienteNome = ClienteId is null || string.IsNullOrWhiteSpace(clienteNome) ? null : clienteNome.Trim();
        VendedorId = vendedorId is Guid atendente && atendente != Guid.Empty ? atendente : null;
        VendedorNome = VendedorId is null || string.IsNullOrWhiteSpace(vendedorNome) ? null : vendedorNome.Trim();
        Comissao = VendedorId is null ? 0 : decimal.Round(comissao < 0 ? 0 : comissao, 2);
        CashbackValor = decimal.Round(cashbackValor < 0 ? 0 : cashbackValor, 2);
        CashbackReservaId = cashbackReservaId is Guid reserva && reserva != Guid.Empty ? reserva : null;
        CashbackTratamento = CashbackValor > 0 || CashbackReservaId is not null ? cashbackTratamento : null;
        RestaurarTrilha(createdAt, updatedAt, null, SyncStatus.Synced);
    }

    public void DefinirCashback(decimal valor, Guid reservaId, TratamentoFiscalCashback tratamento)
    {
        EnsureOpen();
        valor = decimal.Round(valor, 2);
        if (valor <= 0 || reservaId == Guid.Empty)
            throw new DomainException("Cashback da venda é inválido.");
        if (tratamento == TratamentoFiscalCashback.Desconto && valor > Subtotal - DiscountAmount)
            throw new DomainException("Cashback maior que o valor da mercadoria.");

        CashbackValor = valor;
        CashbackReservaId = reservaId;
        CashbackTratamento = tratamento;
        RecalculateTotals();
    }

    public void LimparCashback()
    {
        EnsureOpen();
        CashbackValor = 0;
        CashbackReservaId = null;
        CashbackTratamento = null;
        RecalculateTotals();
    }

    public void DefinirComprador(Guid clienteId, string nome)
    {
        if (Status != SaleStatus.Open)
            throw new DomainException("Só uma venda aberta recebe comprador.");
        if (clienteId == Guid.Empty || string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Comprador inválido.");

        ClienteId = clienteId;
        ClienteNome = nome.Trim();
    }

    public void LimparComprador()
    {
        if (Status != SaleStatus.Open)
            throw new DomainException("Só uma venda aberta recebe comprador.");

        ClienteId = null;
        ClienteNome = null;
    }

    public void DefinirAtendente(Guid vendedorId, string nome)
    {
        if (Status != SaleStatus.Open)
            throw new DomainException("Só uma venda aberta recebe atendente.");
        if (vendedorId == Guid.Empty || string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Atendente inválido.");

        VendedorId = vendedorId;
        VendedorNome = nome.Trim();
    }

    public void RegistrarComissao(decimal percentual)
    {
        EnsureOpen();
        var taxa = decimal.Round(percentual, 2);
        if (taxa < 0 || taxa > 100)
            throw new DomainException("Comissão deve ficar entre 0 e 100.");

        Comissao = VendedorId is null ? 0 : decimal.Round(Total * taxa / 100m, 2);
    }

    public void LimparAtendente()
    {
        if (Status != SaleStatus.Open)
            throw new DomainException("Só uma venda aberta recebe atendente.");

        VendedorId = null;
        VendedorNome = null;
        Comissao = 0;
    }

    private void SubstituirConteudo(IReadOnlyList<SaleItem> items, IReadOnlyList<Payment> payments)
    {
        if (items.Count == 0)
            throw new DomainException("Venda concluída exige itens.");

        Sincronizar(_items, items, (atual, recebido) => atual.CopiarDe(recebido));
        Sincronizar(_payments, payments, (atual, recebido) => atual.CopiarDe(recebido));
    }

    private static void Sincronizar<T>(List<T> atuais, IReadOnlyList<T> recebidos, Action<T, T> copiar)
        where T : Entity
    {
        var ids = recebidos.Select(item => item.Id).ToHashSet();
        atuais.RemoveAll(item => !ids.Contains(item.Id));

        foreach (var recebido in recebidos)
        {
            var atual = atuais.FirstOrDefault(item => item.Id == recebido.Id);
            if (atual is null)
            {
                atuais.Add(recebido);
                continue;
            }

            copiar(atual, recebido);
        }
    }

    public SaleItem AddItem(Product product, decimal quantity)
    {
        EnsureOpen();
        if (!product.IsActive || product.IsDeleted)
            throw new DomainException("Produto inativo não pode ser vendido.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");

        var existing = _items.FirstOrDefault(i => i.ProductId == product.Id);
        if (existing is not null)
        {
            existing.IncreaseQuantity(quantity);
            RecalculateTotals();
            return existing;
        }

        var item = SaleItem.Create(Id, product, quantity);
        _items.Add(item);
        RecalculateTotals();
        return item;
    }

    public SaleItem AdicionarLinha(Product product, decimal quantity, decimal unitPrice, decimal discountAmount)
    {
        EnsureOpen();
        if (!product.IsActive || product.IsDeleted)
            throw new DomainException("Produto inativo não pode ser vendido.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");

        unitPrice = decimal.Round(unitPrice, 2);
        discountAmount = decimal.Round(discountAmount, 2);
        var existing = _items.FirstOrDefault(item =>
            item.ProductId == product.Id &&
            item.UnitPrice == unitPrice &&
            item.DiscountAmount == discountAmount);
        if (existing is not null)
        {
            existing.Acrescentar(quantity, discountAmount);
            RecalculateTotals();
            return existing;
        }

        var item = SaleItem.CriarComercial(Id, product, quantity, unitPrice, discountAmount);
        _items.Add(item);
        RecalculateTotals();
        return item;
    }

    public void UpdateItemQuantity(Guid saleItemId, decimal quantity)
    {
        EnsureOpen();
        var item = GetItem(saleItemId);
        if (quantity <= 0)
        {
            _items.Remove(item);
        }
        else
        {
            item.SetQuantity(quantity);
        }

        RecalculateTotals();
    }

    public void RemoveItem(Guid saleItemId)
    {
        EnsureOpen();
        var item = GetItem(saleItemId);
        _items.Remove(item);
        RecalculateTotals();
    }

    public void DefinirCpfConsumidor(string? cpf)
    {
        CpfConsumidor = string.IsNullOrWhiteSpace(cpf) ? null : new string(cpf.Where(char.IsDigit).ToArray());
        MarkUpdated();
    }

    public void ApplyDiscount(decimal discountAmount)
    {
        EnsureOpen();
        if (discountAmount < 0)
            throw new DomainException("Desconto não pode ser negativo.");
        var abatido = CashbackTratamento == TratamentoFiscalCashback.Desconto ? CashbackValor : 0;
        if (discountAmount + abatido > Subtotal)
            throw new DomainException("Desconto não pode ser maior que o subtotal.");

        DiscountAmount = decimal.Round(discountAmount, 2);
        RecalculateTotals();
    }

    public void ApplySurcharge(decimal surchargeAmount)
    {
        EnsureOpen();
        if (surchargeAmount < 0)
            throw new DomainException("Acréscimo não pode ser negativo.");

        SurchargeAmount = decimal.Round(surchargeAmount, 2);
        RecalculateTotals();
    }

    public Payment AddPayment(
        Guid formaPagamentoId,
        string descricao,
        bool calculaTroco,
        decimal amount,
        decimal? amountReceived = null,
        string? externalReference = null)
    {
        EnsureOpen();
        if (formaPagamentoId == Guid.Empty)
            throw new DomainException("Forma de pagamento inválida.");
        if (string.IsNullOrWhiteSpace(descricao))
            throw new DomainException("Descrição da forma de pagamento é obrigatória.");
        if (amount <= 0)
            throw new DomainException("Valor do pagamento deve ser maior que zero.");
        if (_items.Count == 0)
            throw new DomainException("Carrinho vazio.");

        decimal change = 0;
        if (calculaTroco)
        {
            if (amountReceived is null)
                throw new DomainException("Informe o valor recebido.");

            var received = amountReceived.Value;
            if (received < amount)
                throw new DomainException("Valor recebido insuficiente.");

            change = decimal.Round(received - amount, 2);
            amountReceived = decimal.Round(received, 2);
        }
        else
        {
            amountReceived = null;
        }

        var payment = Payment.Create(Id, formaPagamentoId, descricao, amount, amountReceived, change, externalReference);
        _payments.Add(payment);
        MarkUpdated();
        return payment;
    }

    public void Complete()
    {
        EnsureOpen();
        if (_items.Count == 0)
            throw new DomainException("Não é possível concluir venda sem itens.");

        var paid = PaidAmount;
        if (paid < Total)
            throw new DomainException($"Pagamento incompleto. Faltam {Total - paid:C}.");
        if (paid > Total + 0.009m)
            throw new DomainException("Pagamentos excedem o total da venda.");

        foreach (var payment in _payments)
            payment.Confirm();

        Status = SaleStatus.Completed;
        SoldAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Cancel(Guid cancelledByOperatorId, string reason)
    {
        if (Status != SaleStatus.Completed)
            throw new DomainException("Somente vendas concluídas podem ser canceladas.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo do cancelamento é obrigatório.");

        Status = SaleStatus.Cancelled;
        CancellationReason = reason.Trim();
        CancelledByOperatorId = cancelledByOperatorId;
        CancelledAt = DateTime.UtcNow;

        foreach (var payment in _payments)
            payment.Cancel();

        MarkUpdated();
    }

    public void ReapontarOperador(Guid de, Guid para)
    {
        if (de == Guid.Empty || para == Guid.Empty || de == para)
            return;

        if (OperatorId == de)
            OperatorId = para;
        if (CancelledByOperatorId == de)
            CancelledByOperatorId = para;
    }

    public void CancelPayments(IEnumerable<Payment> payments)
    {
        foreach (var payment in payments)
            payment.Cancel();
    }

    public decimal PaidAmount => _payments
        .Where(p => p.Status != PaymentStatus.Cancelled)
        .Sum(p => p.Amount);

    public decimal RemainingAmount => Math.Max(0, Total - PaidAmount);

    public decimal ChangeAmount => _payments
        .Where(p => p.Status != PaymentStatus.Cancelled)
        .Sum(p => p.ChangeAmount);

    private void RecalculateTotals()
    {
        Subtotal = decimal.Round(_items.Sum(i => i.Subtotal), 2);
        var abatido = CashbackTratamento == TratamentoFiscalCashback.Desconto ? CashbackValor : 0;
        Total = decimal.Round(Subtotal - DiscountAmount - abatido + SurchargeAmount, 2);
        MarkUpdated();
    }

    private SaleItem GetItem(Guid saleItemId)
    {
        return _items.FirstOrDefault(i => i.Id == saleItemId)
            ?? throw new DomainException("Item da venda não encontrado.");
    }

    private void EnsureOpen()
    {
        if (Status != SaleStatus.Open)
            throw new DomainException("Venda não está aberta para edição.");
    }
}
