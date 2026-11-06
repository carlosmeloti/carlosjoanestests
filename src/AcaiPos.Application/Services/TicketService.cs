using System.Globalization;
using System.Xml.Linq;
using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Models;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed class TicketService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly ITicketFormatter _formatter;
    private readonly ITicketPrinter _printer;
    private readonly IAuditService _audit;

    public TicketService(
        IPosDbContext db,
        ICurrentSession session,
        ITicketFormatter formatter,
        ITicketPrinter printer,
        IAuditService audit)
    {
        _db = db;
        _session = session;
        _formatter = formatter;
        _printer = printer;
        _audit = audit;
    }

    public Task<TicketDto> GetTicketAsync(Guid saleId, bool isReprint = false, CancellationToken cancellationToken = default)
    {
        var sale = _db.Sales.FirstOrDefault(s => s.Id == saleId)
            ?? throw new DomainException("Venda não encontrada.");

        return Task.FromResult(BuildTicket(sale, isReprint));
    }

    public Task<TicketDto?> GetLastCompletedTicketAsync(CancellationToken cancellationToken = default)
    {
        if (_session.CurrentTerminal is null)
            return Task.FromResult<TicketDto?>(null);

        var sale = _db.Sales
            .Where(s => s.TerminalId == _session.CurrentTerminal.Id && s.Status == SaleStatus.Completed)
            .OrderByDescending(s => s.SoldAt)
            .FirstOrDefault();

        return Task.FromResult(sale is null ? null : BuildTicket(sale, isReprint: false));
    }

    public Task<IReadOnlyList<TicketDto>> GetTodayTicketsAsync(CancellationToken cancellationToken = default)
    {
        var start = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Local).ToUniversalTime();
        var end = DateTime.SpecifyKind(DateTime.Today.AddDays(1), DateTimeKind.Local).ToUniversalTime();

        var query = _db.Sales.Where(s => s.SoldAt >= start && s.SoldAt < end);
        if (_session.CurrentTerminal is not null)
            query = query.Where(s => s.TerminalId == _session.CurrentTerminal.Id);

        var sales = query
            .OrderByDescending(s => s.SoldAt)
            .ToList();

        var tickets = sales.Select(s => BuildTicket(s, isReprint: false)).ToList();
        return Task.FromResult<IReadOnlyList<TicketDto>>(tickets);
    }

    public string Format(TicketDto ticket) => _formatter.Format(ticket);

    public async Task PrintAsync(Guid saleId, bool isReprint = true, CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new DomainException("Sessão inválida.");

        var ticket = await GetTicketAsync(saleId, isReprint, cancellationToken);
        await _printer.PrintAsync(ticket, cancellationToken);

        await _audit.LogAsync(
            isReprint ? "TICKET_REPRINT" : "TICKET_PRINT",
            "Sale",
            saleId,
            $"Ticket {ticket.TicketNumber}",
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private TicketDto BuildTicket(Domain.Entities.Sale sale, bool isReprint)
    {
        var operatorName = _db.Users.FirstOrDefault(u => u.Id == sale.OperatorId)?.Name ?? "—";
        var terminal = _db.Terminals.FirstOrDefault(t => t.Id == sale.TerminalId);
        var store = terminal is null
            ? null
            : _db.Stores.FirstOrDefault(s => s.Id == terminal.StoreId);

        var items = _db.SaleItems.Where(i => i.SaleId == sale.Id).ToList();
        if (items.Count == 0 && sale.Items.Count > 0)
            items = sale.Items.ToList();

        var payments = _db.Payments.Where(p => p.SaleId == sale.Id).ToList();
        if (payments.Count == 0 && sale.Payments.Count > 0)
            payments = sale.Payments.ToList();

        var documento = _db.DocumentosFiscais
            .Where(item => item.SaleId == sale.Id && item.DeletedAt == null)
            .OrderByDescending(item => item.EmitidoEm)
            .FirstOrDefault();
        var (ibs, cbs) = LerTributos(documento?.Xml);
        var config = _db.ConfiguracoesFiscais.FirstOrDefault(item =>
            item.DeletedAt == null && (store == null || item.StoreId == store.Id));

        return new TicketDto(
            sale.Id,
            sale.TicketNumber,
            store?.Name ?? "AcaiPos",
            store?.Code ?? "LOJA",
            store?.Name ?? "Loja",
            terminal?.Code ?? "PDV",
            operatorName,
            sale.SoldAt,
            sale.Status,
            sale.Subtotal,
            sale.DiscountAmount,
            sale.SurchargeAmount,
            sale.Total,
            payments.Sum(p => p.ChangeAmount),
            items.Select(i => new TicketItemDto(
                i.ProductName,
                i.ProductSku,
                i.Quantity,
                i.UnitPrice,
                i.DiscountAmount,
                i.Subtotal)).ToList(),
            payments
                .Select(p => new TicketPaymentDto(
                    p.Descricao,
                    p.Amount,
                    p.AmountReceived,
                    p.ChangeAmount)).ToList(),
            isReprint,
            documento is not null,
            documento?.Chave,
            documento?.Protocolo,
            documento?.QrCode,
            documento?.UrlChave,
            documento?.Status == StatusDocumentoFiscal.Contingencia,
            sale.CpfConsumidor,
            config?.NomeFantasia,
            config is null ? null : $"{config.Logradouro}, {config.Numero} - {config.Bairro} - {config.Municipio}/{config.Uf}",
            config?.InscricaoEstadual,
            documento?.Numero,
            documento?.Serie,
            config?.Homologacao == true,
            config?.Cnpj,
            ibs,
            cbs,
            sale.ClienteNome,
            sale.VendedorNome);
    }

    private static (decimal? Ibs, decimal? Cbs) LerTributos(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return (null, null);

        try
        {
            var documento = XDocument.Parse(xml);
            var total = documento.Descendants().FirstOrDefault(elemento => elemento.Name.LocalName == "IBSCBSTot");
            if (total is null)
                return (null, null);

            return (Ler(total, "gIBS", "vIBS"), Ler(total, "gCBS", "vCBS"));
        }
        catch (System.Xml.XmlException)
        {
            return (null, null);
        }
    }

    private static decimal? Ler(XElement total, string grupo, string tag)
    {
        var valor = total.Elements().FirstOrDefault(elemento => elemento.Name.LocalName == grupo)
            ?.Elements().FirstOrDefault(elemento => elemento.Name.LocalName == tag)
            ?.Value;
        return decimal.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : null;
    }
}
