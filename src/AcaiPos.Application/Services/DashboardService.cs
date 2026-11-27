using System.Globalization;
using AcaiPos.Application.Abstractions;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public enum PeriodoPainel
{
    Hoje,
    SeteDias,
    TrintaDias
}

public enum IndiceVendedor
{
    Comissao,
    Vendas,
    Produtos,
    Ticket
}

public sealed record PontoDesempenho(string Rotulo, decimal Valor, string? Complemento = null);

public sealed record FatiaDesempenho(string Nome, decimal Valor);

public sealed record ProdutoDesempenho(string Nome, decimal Faturamento, decimal Quantidade);

public sealed record OperadorDesempenho(string Nome, int Vendas, decimal Total);

public sealed record VendedorDesempenho(
    string Nome,
    decimal Comissao,
    decimal Vendas,
    decimal Quantidade,
    decimal TicketMedio);

public sealed record PainelDesempenho(
    decimal Faturamento,
    int Vendas,
    decimal TicketMedio,
    int Canceladas,
    decimal Descontos,
    decimal? VariacaoPercentual,
    bool SeriePorHora,
    IReadOnlyList<PontoDesempenho> Serie,
    IReadOnlyList<FatiaDesempenho> Formas,
    IReadOnlyList<ProdutoDesempenho> Produtos,
    IReadOnlyList<OperadorDesempenho> Operadores,
    IReadOnlyList<VendedorDesempenho> Vendedores);

/// <summary>
/// Lê o desempenho do terminal autenticado no SQLite do caixa.
/// </summary>
public sealed class DashboardService
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly IClock _clock;

    public DashboardService(IPosDbContext db, ICurrentSession session, IClock clock)
    {
        _db = db;
        _session = session;
        _clock = clock;
    }

    public Task<PainelDesempenho> ConsultarAsync(PeriodoPainel periodo, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_session.IsAuthenticated || _session.CurrentUser is null || _session.CurrentTerminal is null)
            throw new DomainException("Sessão inválida. Faça login novamente.");

        if (_session.CurrentUser.Role is not (UserRole.Manager or UserRole.Administrator))
            throw new DomainException("Painel disponível só para gerente e administrador.");

        var dias = periodo switch
        {
            PeriodoPainel.SeteDias => 7,
            PeriodoPainel.TrintaDias => 30,
            _ => 1
        };

        var hoje = ToLocal(_clock.UtcNow).Date;
        var inicio = hoje.AddDays(1 - dias);
        var fim = hoje.AddDays(1);
        var inicioAnterior = inicio.AddDays(-dias);
        var corteUtc = ToUtc(inicio);
        var terminalId = _session.CurrentTerminal.Id;

        var vendas = _db.Sales
            .Where(s => s.TerminalId == terminalId && s.SoldAt >= ToUtc(inicioAnterior) && s.SoldAt < ToUtc(fim))
            .ToList();

        var atuais = vendas.Where(s => s.SoldAt >= corteUtc).ToList();
        var anteriores = vendas.Where(s => s.SoldAt < corteUtc).ToList();
        var concluidas = atuais.Where(s => s.Status == SaleStatus.Completed).ToList();
        var faturamento = concluidas.Sum(s => s.Total);
        var faturamentoAnterior = anteriores.Where(s => s.Status == SaleStatus.Completed).Sum(s => s.Total);
        decimal? variacao = faturamentoAnterior == 0
            ? null
            : decimal.Round((faturamento - faturamentoAnterior) / faturamentoAnterior * 100m, 1);

        var ids = concluidas.Select(s => s.Id).ToHashSet();
        var pagamentos = ids.Count == 0
            ? []
            : _db.Payments.Where(p => ids.Contains(p.SaleId) && p.Status == PaymentStatus.Confirmed).ToList();
        var itens = ids.Count == 0
            ? []
            : _db.SaleItems.Where(i => ids.Contains(i.SaleId)).ToList();

        var serie = periodo == PeriodoPainel.Hoje
            ? PorHora(concluidas)
            : PorDia(concluidas, inicio, dias);

        var formas = pagamentos
            .GroupBy(p => string.IsNullOrWhiteSpace(p.Descricao) ? "—" : p.Descricao)
            .Select(g => new FatiaDesempenho(g.Key, g.Sum(x => x.Amount)))
            .OrderByDescending(x => x.Valor)
            .ToList();

        var produtos = itens
            .GroupBy(i => i.ProductId)
            .Select(g => new ProdutoDesempenho(
                g.Select(x => x.ProductName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "—",
                g.Sum(x => x.Subtotal),
                g.Sum(x => x.Quantity)))
            .OrderByDescending(x => x.Faturamento)
            .Take(5)
            .ToList();

        var idsOperadores = concluidas.Select(s => s.OperatorId).ToHashSet();
        var nomes = idsOperadores.Count == 0
            ? new Dictionary<Guid, string>()
            : _db.Users.Where(u => idsOperadores.Contains(u.Id)).ToDictionary(u => u.Id, u => u.Name);

        var operadores = concluidas
            .GroupBy(s => s.OperatorId)
            .Select(g => new OperadorDesempenho(nomes.GetValueOrDefault(g.Key, "—"), g.Count(), g.Sum(x => x.Total)))
            .OrderByDescending(x => x.Total)
            .Take(5)
            .ToList();

        var quantidadePorVenda = itens
            .GroupBy(i => i.SaleId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        var vendedores = concluidas
            .Where(s => s.VendedorId is Guid id && id != Guid.Empty)
            .GroupBy(s => s.VendedorId!.Value)
            .Select(g =>
            {
                var total = g.Sum(s => s.Total);
                var nome = g.OrderByDescending(s => s.SoldAt)
                    .Select(s => s.VendedorNome)
                    .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "—";
                return new VendedorDesempenho(
                    nome,
                    g.Sum(s => s.Comissao),
                    total,
                    g.Sum(s => quantidadePorVenda.GetValueOrDefault(s.Id)),
                    decimal.Round(total / g.Count(), 2));
            })
            .ToList();

        return Task.FromResult(new PainelDesempenho(
            faturamento,
            concluidas.Count,
            concluidas.Count == 0 ? 0 : decimal.Round(faturamento / concluidas.Count, 2),
            atuais.Count(s => s.Status == SaleStatus.Cancelled),
            concluidas.Sum(s => s.DiscountAmount),
            variacao,
            periodo == PeriodoPainel.Hoje,
            serie,
            formas,
            produtos,
            operadores,
            vendedores));
    }

    private static List<PontoDesempenho> PorHora(List<Sale> vendas)
    {
        var porHora = vendas
            .GroupBy(s => ToLocal(s.SoldAt).Hour)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Total));

        return Enumerable.Range(0, 24)
            .Select(hora => new PontoDesempenho($"{hora:00}h", porHora.GetValueOrDefault(hora)))
            .ToList();
    }

    private static List<PontoDesempenho> PorDia(List<Sale> vendas, DateTime inicio, int dias)
    {
        var porDia = vendas
            .GroupBy(s => ToLocal(s.SoldAt).Date)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Total));

        return Enumerable.Range(0, dias)
            .Select(i =>
            {
                var dia = inicio.AddDays(i);
                return new PontoDesempenho(
                    dia.ToString("dd/MM", Cultura),
                    porDia.GetValueOrDefault(dia),
                    dia.ToString("dddd", Cultura));
            })
            .ToList();
    }

    private static DateTime ToLocal(DateTime value)
        => value.Kind == DateTimeKind.Local
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();

    private static DateTime ToUtc(DateTime local)
        => DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
}
