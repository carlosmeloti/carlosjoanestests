using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed class PedidoLocalService
{
    private readonly IPosDbContext _db;
    private readonly SemaphoreSlim _acesso = new(1, 1);

    public PedidoLocalService(IPosDbContext db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<PedidoRemoto>> ListarAsync(DateTime de, DateTime ate, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() => Task.FromResult(Listar(de, ate, somentePendentes: false)), cancellationToken);

    public Task<IReadOnlyList<PedidoRemoto>> ListarPendentesAsync(DateTime? de, DateTime? ate, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() => Task.FromResult(Listar(de, ate, somentePendentes: true)), cancellationToken);

    public Task<bool> PendenteAsync(Guid id, CancellationToken cancellationToken = default)
        => ComAcessoAsync(
            () => Task.FromResult(_db.Pedidos.Any(item => item.Id == id && item.PendenteHub)),
            cancellationToken);

    public Task<PedidoRemoto> CriarAsync(PedidoRemoto remoto, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() => IncluirAsync(remoto, reter: false, cancellationToken), cancellationToken);

    public Task<PedidoRemoto> ReterAsync(PedidoRemoto remoto, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() => IncluirAsync(remoto, reter: true, cancellationToken), cancellationToken);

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

    public Task<PedidoRemoto> SubstituirItensAsync(
        Guid id,
        ItensPedido corpo,
        StatusPedido? limite,
        CancellationToken cancellationToken = default)
        => ComAcessoAsync(() => TrocarItensAsync(id, corpo, limite, cancellationToken), cancellationToken);

    public Task<PedidoRemoto> EfetivarAsync(Guid id, PagamentoPedido pagamento, CancellationToken cancellationToken = default)
        => AlterarAsync(
            id,
            pagamento.UpdatedAt,
            pedido => pedido.MarcarPago(
                pagamento.SaleId,
                pagamento.Ticket,
                pagamento.FormaPagamentoId,
                pagamento.FormaPagamentoDescricao,
                pagamento.CashRegisterId),
            cancellationToken);

    public Task ConfirmarNoHubAsync(Guid id, DateTime updatedAt, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() =>
        {
            var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id);
            if (pedido is null || !pedido.PendenteHub)
                return Task.CompletedTask;

            var gravada = DateTime.SpecifyKind(pedido.UpdatedAt, DateTimeKind.Utc);
            var enviada = DateTime.SpecifyKind(updatedAt, DateTimeKind.Utc);
            if (gravada > enviada.AddMilliseconds(500))
                return Task.CompletedTask;

            pedido.ConfirmarNoHub();
            return _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task RegistrarRecusaHubAsync(Guid id, string mensagem, CancellationToken cancellationToken = default)
        => ComAcessoAsync(() =>
        {
            var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id && item.PendenteHub);
            if (pedido is null)
                return Task.CompletedTask;

            pedido.RegistrarRecusaHub(mensagem);
            return _db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    private async Task<PedidoRemoto> AlterarAsync(
        Guid id,
        DateTime updatedAt,
        Action<Pedido> acao,
        CancellationToken cancellationToken)
        => await ComAcessoAsync(() =>
        {
            var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id)
                ?? throw new DomainException("Pedido não encontrado.");
            pedido.ConferirAtualizacao(updatedAt);
            acao(pedido);
            return SalvarAsync(pedido, cancellationToken);
        }, cancellationToken);

    private IReadOnlyList<PedidoRemoto> Listar(DateTime? de, DateTime? ate, bool somentePendentes)
    {
        var consulta = _db.Pedidos.AsQueryable();
        if (somentePendentes)
            consulta = consulta.Where(item => item.PendenteHub);
        if (de is DateTime inicioDia && ate is DateTime fimDia)
        {
            var inicio = DateTime.SpecifyKind(inicioDia.Date, DateTimeKind.Local).ToUniversalTime();
            var fim = DateTime.SpecifyKind(fimDia.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            consulta = consulta.Where(item => item.CriadoEm >= inicio && item.CriadoEm < fim);
        }

        var pedidos = consulta.OrderByDescending(item => item.CriadoEm).ToList();
        var ids = pedidos.Select(item => item.Id).ToHashSet();
        var itens = _db.PedidoItens.Where(item => ids.Contains(item.PedidoId)).ToList();
        return pedidos
            .Select(pedido => PedidoRemoto.De(pedido, itens.Where(item => item.PedidoId == pedido.Id)))
            .ToList();
    }

    private async Task<PedidoRemoto> IncluirAsync(PedidoRemoto remoto, bool reter, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(remoto.Numero))
        {
            if (remoto.Id == Guid.Empty)
                remoto.Id = Guid.NewGuid();
            remoto.Numero = Pedido.NumeroDe(remoto.Id);
        }

        var existente = remoto.Id == Guid.Empty
            ? null
            : _db.Pedidos.FirstOrDefault(item => item.Id == remoto.Id);
        if (existente is not null)
        {
            if (!reter)
                throw new DomainException("Pedido já existe.");
            existente.ReterNoHub();
            await _db.SaveChangesAsync(cancellationToken);
            return Mapear(existente);
        }

        var pedido = Materializar(remoto);
        if (reter)
            pedido.ReterNoHub();
        _db.Add(pedido);
        await _db.SaveChangesAsync(cancellationToken);
        return PedidoRemoto.De(pedido, pedido.Itens);
    }

    private async Task<PedidoRemoto> TrocarItensAsync(
        Guid id,
        ItensPedido corpo,
        StatusPedido? limite,
        CancellationToken cancellationToken)
    {
        var pedido = _db.Pedidos.FirstOrDefault(item => item.Id == id)
            ?? throw new DomainException("Pedido não encontrado.");
        pedido.ConferirAtualizacao(corpo.UpdatedAt);
        var novos = corpo.Itens.Select(item => PedidoItem.Criar(
            item.ProductId,
            item.ProductName,
            item.ProductSku,
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount,
            item.Observacao)).ToList();
        var extra = Math.Max(0, corpo.Desconto - novos.Sum(item => item.DiscountAmount));
        pedido.SubstituirItens(novos, extra, corpo.Acrescimo, limite);
        AplicarEntrega(pedido, corpo);
        var mantidos = pedido.Itens.Select(item => item.Id).ToHashSet();
        foreach (var antigo in _db.PedidoItens.Where(item => item.PedidoId == pedido.Id).ToList())
        {
            if (!mantidos.Contains(antigo.Id))
                _db.Remove(antigo);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    private static void AplicarEntrega(Pedido pedido, ItensPedido corpo)
    {
        if (corpo.AtualizarEntrega)
            pedido.DefinirEntrega(corpo.TipoEntrega, corpo.Endereco, corpo.Telefone, corpo.Observacao, corpo.ClienteNome);
        if (corpo.AtualizarForma)
            pedido.InformarForma(corpo.FormaPagamentoId, corpo.FormaPagamentoDescricao);
    }

    private async Task<PedidoRemoto> SalvarAsync(Pedido pedido, CancellationToken cancellationToken)
    {
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

    private PedidoRemoto Mapear(Pedido pedido)
    {
        var itens = _db.PedidoItens.Where(item => item.PedidoId == pedido.Id).ToList();
        return PedidoRemoto.De(pedido, itens);
    }

    private async Task<T> ComAcessoAsync<T>(Func<Task<T>> acao, CancellationToken cancellationToken)
    {
        await _acesso.WaitAsync(cancellationToken);
        try
        {
            return await acao();
        }
        finally
        {
            _acesso.Release();
        }
    }

    private async Task ComAcessoAsync(Func<Task> acao, CancellationToken cancellationToken)
    {
        await _acesso.WaitAsync(cancellationToken);
        try
        {
            await acao();
        }
        finally
        {
            _acesso.Release();
        }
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
            remoto.Id == Guid.Empty ? null : remoto.Id,
            remoto.LevaMaquineta,
            remoto.MomentoPix,
            remoto.CobrancaPix,
            remoto.ReferenciaPix);
    }
}
