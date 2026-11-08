using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed class PedidoLocalService
{
    private readonly IPosDbContext _db;

    public PedidoLocalService(IPosDbContext db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<PedidoRemoto>> ListarAsync(DateTime de, DateTime ate, CancellationToken cancellationToken = default)
    {
        var inicio = DateTime.SpecifyKind(de.Date, DateTimeKind.Local).ToUniversalTime();
        var fim = DateTime.SpecifyKind(ate.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
        var pedidos = _db.Pedidos
            .Where(item => item.CriadoEm >= inicio && item.CriadoEm < fim)
            .OrderByDescending(item => item.CriadoEm)
            .ToList();
        var ids = pedidos.Select(item => item.Id).ToHashSet();
        var itens = _db.PedidoItens.Where(item => ids.Contains(item.PedidoId)).ToList();
        IReadOnlyList<PedidoRemoto> lista = pedidos
            .Select(pedido => PedidoRemoto.De(pedido, itens.Where(item => item.PedidoId == pedido.Id)))
            .ToList();
        return Task.FromResult(lista);
    }

    public async Task<PedidoRemoto> CriarAsync(PedidoRemoto remoto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(remoto.Numero))
        {
            if (remoto.Id == Guid.Empty)
                remoto.Id = Guid.NewGuid();
            remoto.Numero = Pedido.NumeroDe(remoto.Id);
        }
        var pedido = Materializar(remoto);
        _db.Add(pedido);
        await _db.SaveChangesAsync(cancellationToken);
        return PedidoRemoto.De(pedido, pedido.Itens);
    }

    public Task<PedidoRemoto> AvancarAsync(Guid id, DateTime updatedAt, CancellationToken cancellationToken = default)
        => AlterarAsync(id, updatedAt, pedido => pedido.Avancar(), cancellationToken);

    public Task<PedidoRemoto> IrParaAsync(Guid id, DateTime updatedAt, StatusPedido status, CancellationToken cancellationToken = default)
        => AlterarAsync(id, updatedAt, pedido => pedido.IrPara(status), cancellationToken);

    public Task<PedidoRemoto> CancelarAsync(Guid id, DateTime updatedAt, string motivo, CancellationToken cancellationToken = default)
        => AlterarAsync(id, updatedAt, pedido => pedido.Cancelar(motivo), cancellationToken);

    public Task<PedidoRemoto> InformarFormaAsync(
        Guid id,
        DateTime updatedAt,
        Guid? formaId,
        string? descricao,
        CancellationToken cancellationToken = default)
        => AlterarAsync(id, updatedAt, pedido => pedido.InformarForma(formaId, descricao), cancellationToken);

    public async Task<PedidoRemoto> EfetivarAsync(Guid id, PagamentoPedido pagamento, CancellationToken cancellationToken = default)
    {
        var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id)
            ?? throw new DomainException("Pedido não encontrado.");
        pedido.ConferirAtualizacao(pagamento.UpdatedAt);
        pedido.MarcarPago(
            pagamento.SaleId,
            pagamento.Ticket,
            pagamento.FormaPagamentoId,
            pagamento.FormaPagamentoDescricao,
            pagamento.CashRegisterId);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    private async Task<PedidoRemoto> AlterarAsync(
        Guid id,
        DateTime updatedAt,
        Action<Pedido> acao,
        CancellationToken cancellationToken)
    {
        var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id)
            ?? throw new DomainException("Pedido não encontrado.");
        pedido.ConferirAtualizacao(updatedAt);
        acao(pedido);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    private PedidoRemoto Mapear(Pedido pedido)
    {
        var itens = _db.PedidoItens.Where(item => item.PedidoId == pedido.Id).ToList();
        return PedidoRemoto.De(pedido, itens);
    }

    private static Pedido Materializar(PedidoRemoto remoto)
    {
        var itens = remoto.Itens.Select(item => PedidoItem.Criar(
            item.ProductId,
            item.ProductName,
            item.ProductSku,
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount,
            item.Observacao)).ToList();
        return Pedido.Criar(
            remoto.LojaId,
            remoto.Canal,
            remoto.Numero,
            remoto.TipoEntrega,
            remoto.Pagamento,
            itens,
            remoto.NomePlataforma,
            remoto.IdExterno,
            remoto.ClienteId,
            remoto.ClienteNome,
            remoto.VendedorId,
            remoto.VendedorNome,
            remoto.Telefone,
            remoto.Endereco,
            remoto.Observacao,
            remoto.Acrescimo,
            Math.Max(0, remoto.Desconto - itens.Sum(item => item.DiscountAmount)),
            remoto.FormaPagamentoId,
            remoto.FormaPagamentoDescricao,
            remoto.SaleId,
            remoto.Ticket,
            remoto.CashRegisterId,
            remoto.Id == Guid.Empty ? null : remoto.Id);
    }
}
