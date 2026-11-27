using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Repositories;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class LoteService : ILoteService
{
    private readonly ILoteRepository _lotes;
    private readonly IUnitOfWork _unitOfWork;
        private readonly CentralDbContext _db;
        private readonly ILogger<LoteService> _logger;
        private readonly CashbackServico _cashback;

        public LoteService(
            ILoteRepository lotes,
            IUnitOfWork unitOfWork,
            CentralDbContext db,
            ILogger<LoteService> logger,
            CashbackServico cashback)
        {
            _lotes = lotes;
            _unitOfWork = unitOfWork;
            _db = db;
            _logger = logger;
            _cashback = cashback;
        }

    public async Task<ResultadoLote> ReceberAsync(
        Guid terminalId,
        Guid storeId,
        LoteRequest lote,
        CancellationToken cancellationToken)
    {
        var recusa = Validar(lote, terminalId, storeId)
            ?? await RecusarOperadorDeOutraLojaAsync(lote, storeId, cancellationToken);
        if (recusa is not null)
        {
            _logger.LogWarning("Lote recusado do terminal {TerminalId}: {Mensagem}", terminalId, recusa);
            return new LoteRecusado(recusa);
        }

        try
        {
            var aceitos = new List<ItemAceito>();
            await _unitOfWork.ExecutarAsync(async () =>
            {
                foreach (var venda in lote.Vendas)
                {
                    var gravada = await UpsertVendaAsync(venda, cancellationToken);
                    await _cashback.ConciliarVendaAsync(gravada, cancellationToken);
                    aceitos.Add(new ItemAceito(nameof(SyncAggregateType.Sale), venda.Id));
                }

                foreach (var caixa in lote.Caixas)
                {
                    await UpsertCaixaAsync(caixa, cancellationToken);
                    aceitos.Add(new ItemAceito(nameof(SyncAggregateType.CashRegister), caixa.Id));
                }

                foreach (var movimento in lote.MovimentacoesCaixa)
                {
                    await UpsertMovimentoCaixaAsync(movimento, cancellationToken);
                    aceitos.Add(new ItemAceito(nameof(SyncAggregateType.CashMovement), movimento.Id));
                }

                foreach (var movimento in lote.MovimentacoesEstoque)
                {
                    await UpsertEstoqueAsync(storeId, movimento, cancellationToken);
                    aceitos.Add(new ItemAceito(nameof(SyncAggregateType.StockMovement), movimento.Id));
                }

                foreach (var documento in lote.DocumentosFiscais)
                {
                    await UpsertDocumentoAsync(documento, cancellationToken);
                    aceitos.Add(new ItemAceito(nameof(SyncAggregateType.DocumentoFiscal), documento.Id));
                }
            }, cancellationToken);

            foreach (var item in aceitos)
                _logger.LogInformation(
                    "Lote do terminal {TerminalId} aceitou {Tipo} {AggregateId}",
                    terminalId,
                    item.Tipo,
                    item.Id);

            return new LoteAceito(aceitos);
        }
        catch (DomainException ex)
        {
            _logger.LogWarning("Lote recusado do terminal {TerminalId}: {Mensagem}", terminalId, ex.Message);
            return new LoteRecusado(ex.Message);
        }
    }

    private async Task<Sale> UpsertVendaAsync(VendaLote venda, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var itens = venda.Itens.Select(item => SaleItem.Restaurar(
            item.Id,
            venda.Id,
            item.ProductId,
            item.ProductName,
            item.ProductSku,
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount,
            item.Subtotal)).ToList();
        var pagamentos = venda.Pagamentos.Select(pagamento => Payment.Restaurar(
            pagamento.Id,
            venda.Id,
            pagamento.FormaPagamentoId,
            pagamento.Descricao,
            pagamento.Amount,
            pagamento.AmountReceived,
            pagamento.ChangeAmount,
            pagamento.ExternalReference,
            pagamento.Status,
            pagamento.PaidAt ?? agora)).ToList();

        var existente = await _lotes.ObterVendaAsync(venda.Id, cancellationToken);
        if (existente is null)
        {
            var criada = Sale.Restaurar(
                venda.Id,
                venda.CashRegisterId,
                venda.TerminalId,
                venda.StoreId,
                venda.OperatorId,
                venda.SoldAt ?? agora,
                venda.Subtotal,
                venda.DiscountAmount,
                venda.SurchargeAmount,
                venda.Total,
                venda.Status,
                venda.Origin,
                venda.CancellationReason,
                venda.CancelledByOperatorId,
                venda.CancelledAt,
                venda.TicketNumber,
                venda.CpfConsumidor,
                venda.CreatedAt ?? agora,
                venda.UpdatedAt ?? agora,
                itens,
                pagamentos,
                venda.ClienteId,
                venda.ClienteNome,
                venda.VendedorId,
                venda.VendedorNome,
                venda.Comissao,
                venda.CashbackValor,
                venda.CashbackReservaId,
                venda.CashbackTratamento);
            _lotes.Adicionar(criada);
            return criada;
        }

        existente.AplicarEspelho(
            venda.CashRegisterId,
            venda.TerminalId,
            venda.StoreId,
            venda.OperatorId,
            venda.SoldAt ?? agora,
            venda.Subtotal,
            venda.DiscountAmount,
            venda.SurchargeAmount,
            venda.Total,
            venda.Status,
            venda.Origin,
            venda.CancellationReason,
            venda.CancelledByOperatorId,
            venda.CancelledAt,
            venda.TicketNumber,
            venda.CpfConsumidor,
            venda.CreatedAt ?? existente.CreatedAt,
            venda.UpdatedAt ?? agora,
            itens,
            pagamentos,
            venda.ClienteId,
            venda.ClienteNome,
            venda.VendedorId,
            venda.VendedorNome,
            venda.Comissao,
            venda.CashbackValor,
            venda.CashbackReservaId,
            venda.CashbackTratamento);
        return existente;
    }

    private async Task UpsertCaixaAsync(CaixaLote caixa, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var existente = await _lotes.ObterCaixaAsync(caixa.Id, cancellationToken);
        if (existente is null)
        {
            _lotes.Adicionar(CashRegister.Restaurar(
                caixa.Id,
                caixa.TerminalId,
                caixa.StoreId,
                caixa.OperatorId,
                caixa.OpenedAt ?? agora,
                caixa.ClosedAt,
                caixa.OpeningAmount,
                caixa.CountedAmount,
                caixa.ExpectedAmount,
                caixa.DifferenceAmount,
                caixa.Status,
                caixa.ClosedByOperatorId,
                caixa.ClosingNotes,
                caixa.CreatedAt ?? agora,
                caixa.UpdatedAt ?? agora));
            return;
        }

        existente.AplicarEspelho(
            caixa.TerminalId,
            caixa.StoreId,
            caixa.OperatorId,
            caixa.OpenedAt ?? agora,
            caixa.ClosedAt,
            caixa.OpeningAmount,
            caixa.CountedAmount,
            caixa.ExpectedAmount,
            caixa.DifferenceAmount,
            caixa.Status,
            caixa.ClosedByOperatorId,
            caixa.ClosingNotes,
            caixa.CreatedAt ?? existente.CreatedAt,
            caixa.UpdatedAt ?? agora);
    }

    private async Task UpsertMovimentoCaixaAsync(MovimentoCaixaLote movimento, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var existente = await _lotes.ObterMovimentoCaixaAsync(movimento.Id, cancellationToken);
        if (existente is null)
        {
            _lotes.Adicionar(CashMovement.Restaurar(
                movimento.Id,
                movimento.CashRegisterId,
                movimento.TerminalId,
                movimento.OperatorId,
                movimento.Type,
                movimento.Amount,
                movimento.Reason,
                movimento.OccurredAt ?? agora,
                movimento.CreatedAt ?? agora,
                movimento.UpdatedAt ?? agora,
                movimento.DeletedAt));
            return;
        }

        existente.AplicarEspelho(
            movimento.CashRegisterId,
            movimento.TerminalId,
            movimento.OperatorId,
            movimento.Type,
            movimento.Amount,
            movimento.Reason,
            movimento.OccurredAt ?? agora,
            movimento.CreatedAt ?? existente.CreatedAt,
            movimento.UpdatedAt ?? agora,
            movimento.DeletedAt);
    }

    private async Task UpsertEstoqueAsync(Guid storeId, MovimentoEstoqueLote movimento, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var existente = await _lotes.ObterEstoqueAsync(movimento.Id, cancellationToken);
        if (existente is null)
        {
            _lotes.Adicionar(StockMovement.Restaurar(
                movimento.Id,
                movimento.ProductId,
                movimento.SaleId,
                movimento.OperatorId,
                movimento.Type,
                movimento.Quantity,
                movimento.PreviousQuantity,
                movimento.ResultingQuantity,
                movimento.Reason,
                movimento.OccurredAt ?? agora,
                movimento.CreatedAt ?? agora,
                movimento.UpdatedAt ?? agora,
                movimento.DeletedAt,
                movimento.Observacao,
                movimento.OperacaoId,
                movimento.MovimentoManualId));
            if (movimento.DeletedAt is null)
                await SomarDeltaDoProdutoAsync(storeId, movimento.ProductId, movimento.Quantity, cancellationToken);
            return;
        }

        existente.AplicarEspelho(
            movimento.ProductId,
            movimento.SaleId,
            movimento.OperatorId,
            movimento.Type,
            movimento.Quantity,
            movimento.PreviousQuantity,
            movimento.ResultingQuantity,
            movimento.Reason,
            movimento.OccurredAt ?? agora,
            movimento.CreatedAt ?? existente.CreatedAt,
            movimento.UpdatedAt ?? agora,
            movimento.DeletedAt,
            movimento.Observacao,
            movimento.OperacaoId,
            movimento.MovimentoManualId);
    }

    private async Task UpsertDocumentoAsync(DocumentoFiscalLote documento, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var emitidoEm = documento.EmitidoEm ?? agora;
        var criadoEm = documento.CreatedAt ?? agora;
        var atualizadoEm = documento.UpdatedAt ?? agora;
        var existente = await _lotes.ObterDocumentoAsync(documento.Id, cancellationToken);
        if (existente is not null && _db.Entry(existente).Property<Guid>("StoreId").CurrentValue != documento.StoreId)
            throw new DomainException("Lote de outra loja.");

        if (existente is null)
        {
            var criado = DocumentoFiscal.Restaurar(
                documento.Id,
                documento.SaleId,
                documento.Modelo,
                documento.Serie,
                documento.Numero,
                documento.Chave,
                documento.TipoEmissao,
                documento.Status,
                documento.Protocolo,
                documento.CStat,
                documento.Motivo,
                documento.QrCode,
                documento.UrlChave,
                documento.Xml ?? string.Empty,
                documento.ProtocoloCancelamento,
                documento.XmlEvento,
                emitidoEm,
                documento.AutorizadoEm,
                documento.CanceladoEm,
                criadoEm,
                atualizadoEm);
            _lotes.Adicionar(criado);
            MarcarLoja(criado, documento.StoreId, documento.TerminalId);
            return;
        }

        existente.AplicarEspelho(
            documento.SaleId,
            documento.Modelo,
            documento.Serie,
            documento.Numero,
            documento.Chave,
            documento.TipoEmissao,
            documento.Status,
            documento.Protocolo,
            documento.CStat,
            documento.Motivo,
            documento.QrCode,
            documento.UrlChave,
            documento.Xml ?? string.Empty,
            documento.ProtocoloCancelamento,
            documento.XmlEvento,
            emitidoEm,
            documento.AutorizadoEm,
            documento.CanceladoEm,
            criadoEm,
            atualizadoEm);
        MarcarLoja(existente, documento.StoreId, documento.TerminalId);
    }

    private void MarcarLoja(DocumentoFiscal documento, Guid storeId, Guid terminalId)
    {
        _db.Entry(documento).Property("StoreId").CurrentValue = storeId;
        _db.Entry(documento).Property("TerminalId").CurrentValue = terminalId;
    }

    private async Task SomarDeltaDoProdutoAsync(
        Guid storeId,
        Guid productId,
        decimal delta,
        CancellationToken cancellationToken)
    {
        if (delta == 0 || productId == Guid.Empty)
            return;

        var saldo = await _db.SaldosLoja.FirstOrDefaultAsync(
            item => item.ProductId == productId && item.LojaId == storeId,
            cancellationToken);
        saldo?.Somar(delta, DateTime.UtcNow);
    }

    private static string? Validar(LoteRequest lote, Guid terminalId, Guid storeId)
    {
        if (lote.Vendas.Count == 0
            && lote.Caixas.Count == 0
            && lote.MovimentacoesCaixa.Count == 0
            && lote.MovimentacoesEstoque.Count == 0
            && lote.DocumentosFiscais.Count == 0)
            return "Lote vazio.";

        if (IdsRepetidos(lote))
            return "Lote repete o identificador de um agregado.";

        foreach (var venda in lote.Vendas)
        {
            if (venda.StoreId != storeId || venda.TerminalId != terminalId)
                return "Lote de outra loja.";
            if (venda.Status is not (SaleStatus.Completed or SaleStatus.Cancelled))
                return "Somente venda concluída ou cancelada entra no lote.";
            if (venda.Itens.Count == 0)
                return "Venda concluída exige itens.";
        }

        foreach (var caixa in lote.Caixas)
        {
            if (caixa.StoreId != storeId || caixa.TerminalId != terminalId)
                return "Lote de outra loja.";
        }

        foreach (var movimento in lote.MovimentacoesCaixa)
        {
            if (movimento.TerminalId != terminalId)
                return "Lote de outra loja.";
        }

        foreach (var documento in lote.DocumentosFiscais)
        {
            if (documento.StoreId != storeId || documento.TerminalId != terminalId)
                return "Lote de outra loja.";
            if (string.IsNullOrWhiteSpace(documento.Xml))
                return "Documento fiscal exige o XML.";
            if (documento.Status == StatusDocumentoFiscal.Rejeitada)
                return "Documento fiscal rejeitado não entra no lote.";
        }

        return null;
    }

    private async Task<string?> RecusarOperadorDeOutraLojaAsync(LoteRequest lote, Guid storeId, CancellationToken cancellationToken)
    {
        var ids = new HashSet<Guid>();
        foreach (var venda in lote.Vendas)
        {
            if (venda.OperatorId != Guid.Empty)
                ids.Add(venda.OperatorId);
            if (venda.CancelledByOperatorId is Guid cancelou && cancelou != Guid.Empty)
                ids.Add(cancelou);
        }

        foreach (var caixa in lote.Caixas)
        {
            if (caixa.OperatorId != Guid.Empty)
                ids.Add(caixa.OperatorId);
            if (caixa.ClosedByOperatorId is Guid fechou && fechou != Guid.Empty)
                ids.Add(fechou);
        }

        foreach (var movimento in lote.MovimentacoesCaixa)
        {
            if (movimento.OperatorId != Guid.Empty)
                ids.Add(movimento.OperatorId);
        }

        foreach (var movimento in lote.MovimentacoesEstoque)
        {
            if (movimento.OperatorId is Guid operador && operador != Guid.Empty)
                ids.Add(operador);
        }

        if (ids.Count == 0)
            return null;

        var vinculos = await _db.VinculosLoja
            .Where(item => ids.Contains(item.UsuarioId))
            .Select(item => new { item.UsuarioId, item.LojaId })
            .ToListAsync(cancellationToken);

        foreach (var grupo in vinculos.GroupBy(item => item.UsuarioId))
        {
            if (grupo.All(item => item.LojaId != storeId))
                return "Operador de outra loja.";
        }

        return null;
    }

    private static bool IdsRepetidos(LoteRequest lote)
    {
        return Repete(lote.Vendas.Select(item => item.Id))
            || Repete(lote.Caixas.Select(item => item.Id))
            || Repete(lote.MovimentacoesCaixa.Select(item => item.Id))
            || Repete(lote.MovimentacoesEstoque.Select(item => item.Id))
            || Repete(lote.DocumentosFiscais.Select(item => item.Id));
    }

    private static bool Repete(IEnumerable<Guid> ids)
    {
        var vistos = new HashSet<Guid>();
        return ids.Any(id => !vistos.Add(id));
    }
}
