using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Hub.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Services;

public sealed class PedidoService
{
    private readonly HubDbContext _db;
    private readonly OrcamentoService _orcamentos;

    public PedidoService(HubDbContext db, OrcamentoService orcamentos)
    {
        _db = db;
        _orcamentos = orcamentos;
    }

    public async Task<List<PedidoRemoto>> ListarAsync(DateTime? de, DateTime? ate, CancellationToken cancellationToken)
    {
        var lojaId = await _orcamentos.LojaAsync(cancellationToken);
        var consulta = _db.Pedidos.Include(item => item.Itens).Where(item => item.LojaId == lojaId);
        if (de is DateTime inicio && ate is DateTime fim)
        {
            var deUtc = DateTime.SpecifyKind(inicio.Date, DateTimeKind.Local).ToUniversalTime();
            var ateUtc = DateTime.SpecifyKind(fim.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            consulta = consulta.Where(item => item.CriadoEm >= deUtc && item.CriadoEm < ateUtc);
        }

        var linhas = await consulta.OrderByDescending(item => item.CriadoEm).ToListAsync(cancellationToken);
        return linhas.Select(Mapear).ToList();
    }

    public async Task<PedidoRemoto> GravarAsync(PedidoRemoto remoto, CancellationToken cancellationToken)
    {
        var lojaId = await ExigirLojaAsync(cancellationToken);
        if (remoto.Id != Guid.Empty && await _db.Pedidos.AnyAsync(item => item.Id == remoto.Id, cancellationToken))
            throw new DomainException("Pedido já existe.");

        if (string.IsNullOrWhiteSpace(remoto.Numero))
        {
            if (remoto.Id == Guid.Empty)
                remoto.Id = Guid.NewGuid();
            remoto.Numero = Pedido.NumeroDe(remoto.Id);
        }
        var pedido = Materializar(remoto, lojaId);
        _db.Pedidos.Add(pedido);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    public async Task<PedidoRemoto> AvancarAsync(Guid id, DateTime updatedAt, CancellationToken cancellationToken)
        => await AlterarAsync(id, updatedAt, pedido => pedido.Avancar(), cancellationToken);

    public async Task<PedidoRemoto> IrParaAsync(Guid id, DateTime updatedAt, StatusPedido status, CancellationToken cancellationToken)
        => await AlterarAsync(id, updatedAt, pedido => pedido.IrPara(status), cancellationToken);

    public async Task<PedidoRemoto> CancelarAsync(Guid id, DateTime updatedAt, string motivo, CancellationToken cancellationToken)
        => await AlterarAsync(id, updatedAt, pedido => pedido.Cancelar(motivo), cancellationToken);

    public async Task<PedidoRemoto> InformarFormaAsync(Guid id, FormaPedido forma, CancellationToken cancellationToken)
        => await AlterarAsync(id, forma.UpdatedAt, pedido => pedido.InformarForma(forma.FormaPagamentoId, forma.FormaPagamentoDescricao), cancellationToken);

    public async Task<PedidoRemoto> EfetivarAsync(Guid id, PagamentoPedido pagamento, CancellationToken cancellationToken)
        => await AlterarAsync(
            id,
            pagamento.UpdatedAt,
            pedido => pedido.MarcarPago(
                pagamento.SaleId,
                pagamento.Ticket,
                pagamento.FormaPagamentoId,
                pagamento.FormaPagamentoDescricao,
                pagamento.CashRegisterId),
            cancellationToken);

    private async Task<PedidoRemoto> AlterarAsync(Guid id, DateTime updatedAt, Action<Pedido> acao, CancellationToken cancellationToken)
    {
        var pedido = await _db.Pedidos.Include(item => item.Itens).FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainException("Pedido não encontrado.");
        pedido.ConferirAtualizacao(updatedAt);
        acao(pedido);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    private async Task<Guid> ExigirLojaAsync(CancellationToken cancellationToken)
    {
        var lojaId = await _orcamentos.LojaAsync(cancellationToken);
        if (lojaId == Guid.Empty)
            throw new DomainException("O hub ainda não conhece a loja da inscrição.");
        return lojaId;
    }

    private static Pedido Materializar(PedidoRemoto remoto, Guid lojaId)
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
            lojaId,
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

    private static PedidoRemoto Mapear(Pedido pedido)
        => PedidoRemoto.De(pedido, pedido.Itens);
}
