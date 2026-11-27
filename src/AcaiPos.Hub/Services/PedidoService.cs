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
        if (remoto.Id != Guid.Empty)
        {
            var existente = await _db.Pedidos.Include(item => item.Itens)
                .FirstOrDefaultAsync(item => item.Id == remoto.Id, cancellationToken);
            if (existente is not null)
            {
                if (MesmoEstado(existente, remoto))
                    return Mapear(existente);
                throw new DomainException("O pedido no hub está diferente do caixa.");
            }
        }

        if (string.IsNullOrWhiteSpace(remoto.Numero))
        {
            if (remoto.Id == Guid.Empty)
                remoto.Id = Guid.NewGuid();
            remoto.Numero = Pedido.NumeroDe(remoto.Id);
        }
        var pagamentoInformado = remoto.Pagamento;
        if (pagamentoInformado == SituacaoPagamentoPedido.Estornado)
            remoto.Pagamento = SituacaoPagamentoPedido.Pago;
        var pedido = Materializar(remoto, lojaId);
        remoto.Pagamento = pagamentoInformado;
        AplicarEstado(pedido, remoto);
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

    public async Task<PedidoRemoto> SincronizarCobrancaAsync(Guid id, EstadoCobrancaPix estado, string? referencia, CancellationToken cancellationToken)
    {
        var pedido = await _db.Pedidos.Include(item => item.Itens).FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainException("Pedido não encontrado.");
        if (pedido.CobrancaPix == estado && pedido.ReferenciaPix == referencia)
            return Mapear(pedido);

        pedido.AtualizarCobranca(estado, referencia);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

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

    public async Task<AjusteAlteracaoPedido> ObterAjusteAsync(CancellationToken cancellationToken)
    {
        var ajuste = await _db.AjustesPedido.FirstOrDefaultAsync(item => item.Id == 1, cancellationToken);
        return new AjusteAlteracaoPedido
        {
            AlteracaoApartirDe = Pedido.CorteAlteracao(LerCorte(ajuste?.AlteracaoApartirDe))
        };
    }

    public async Task<AjusteAlteracaoPedido> DefinirAjusteAsync(StatusPedido? apartirDe, CancellationToken cancellationToken)
    {
        if (apartirDe is not null && Pedido.CorteAlteracao(apartirDe) is null)
            throw new DomainException("O status de bloqueio do pedido é inválido.");

        var corte = Pedido.CorteAlteracao(apartirDe);
        var ajuste = await _db.AjustesPedido.FirstOrDefaultAsync(item => item.Id == 1, cancellationToken);
        if (ajuste is null)
        {
            ajuste = new AjustePedidoHub { Id = 1 };
            _db.AjustesPedido.Add(ajuste);
        }

        ajuste.AlteracaoApartirDe = corte is null ? null : (int)corte.Value;
        await _db.SaveChangesAsync(cancellationToken);
        return new AjusteAlteracaoPedido { AlteracaoApartirDe = corte };
    }

    public async Task<PedidoRemoto> SubstituirItensAsync(Guid id, ItensPedido corpo, CancellationToken cancellationToken)
    {
        var ajuste = await ObterAjusteAsync(cancellationToken);
        var pedido = await _db.Pedidos.Include(item => item.Itens).FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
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
        pedido.SubstituirItens(novos, extra, corpo.Acrescimo, ajuste.AlteracaoApartirDe);
        if (corpo.AtualizarEntrega)
            pedido.DefinirEntrega(corpo.TipoEntrega, corpo.Endereco, corpo.Telefone, corpo.Observacao, corpo.ClienteNome);
        if (corpo.AtualizarForma)
            pedido.InformarForma(corpo.FormaPagamentoId, corpo.FormaPagamentoDescricao);
        var mantidos = pedido.Itens.Select(item => item.Id).ToHashSet();
        var orfaos = await _db.ItensPedido.Where(item => item.PedidoId == id).ToListAsync(cancellationToken);
        foreach (var antigo in orfaos)
        {
            if (!mantidos.Contains(antigo.Id))
                _db.ItensPedido.Remove(antigo);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pedido);
    }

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
            remoto.Id == Guid.Empty ? null : remoto.Id,
            remoto.LevaMaquineta,
            remoto.MomentoPix,
            remoto.CobrancaPix,
            remoto.ReferenciaPix);
    }

    private static void AplicarEstado(Pedido pedido, PedidoRemoto remoto)
    {
        if (remoto.Status == StatusPedido.Cancelado)
        {
            pedido.Cancelar(string.IsNullOrWhiteSpace(remoto.MotivoCancelamento)
                ? "Cancelado no caixa."
                : remoto.MotivoCancelamento);
            return;
        }

        if (remoto.Status != StatusPedido.Recebido)
            pedido.IrPara(remoto.Status);
        if (remoto.Status == StatusPedido.Finalizado && remoto.FinalizadoEm is DateTime finalizadoEm)
            pedido.AdotarFinalizadoEm(finalizadoEm);
    }

    private static bool MesmoEstado(Pedido pedido, PedidoRemoto remoto)
    {
        if (pedido.Status != remoto.Status
            || pedido.Pagamento != remoto.Pagamento
            || pedido.TipoEntrega != remoto.TipoEntrega
            || pedido.Canal != remoto.Canal
            || pedido.SaleId != Vazio(remoto.SaleId)
            || pedido.FormaPagamentoId != Vazio(remoto.FormaPagamentoId)
            || pedido.Ticket != Texto(remoto.Ticket)
            || pedido.FormaPagamentoDescricao != Texto(remoto.FormaPagamentoDescricao)
            || pedido.MotivoCancelamento != Texto(remoto.MotivoCancelamento)
            || pedido.Numero != (remoto.Numero ?? string.Empty).Trim()
            || pedido.Total != remoto.Total
            || pedido.Endereco != Texto(remoto.Endereco)
            || pedido.Telefone != Texto(remoto.Telefone)
            || pedido.Observacao != Texto(remoto.Observacao)
            || !MesmoInstante(pedido.FinalizadoEm, remoto.FinalizadoEm))
            return false;

        var locais = pedido.Itens.OrderBy(item => item.ProductId).ThenBy(item => item.ProductName).ToList();
        var remotos = remoto.Itens.OrderBy(item => item.ProductId).ThenBy(item => item.ProductName).ToList();
        if (locais.Count != remotos.Count)
            return false;

        for (var i = 0; i < locais.Count; i++)
        {
            if (locais[i].ProductId != remotos[i].ProductId
                || locais[i].Quantity != remotos[i].Quantity
                || locais[i].UnitPrice != remotos[i].UnitPrice
                || locais[i].DiscountAmount != remotos[i].DiscountAmount)
                return false;
        }

        return true;
    }

    private static StatusPedido? LerCorte(int? valor)
        => valor is int numero && Enum.IsDefined(typeof(StatusPedido), numero)
            ? Pedido.CorteAlteracao((StatusPedido)numero)
            : null;

    private static Guid? Vazio(Guid? id) => id is null || id == Guid.Empty ? null : id;

    private static string? Texto(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static bool MesmoInstante(DateTime? gravado, DateTime? recebido)
    {
        if (gravado is null && recebido is null)
            return true;
        if (gravado is null || recebido is null)
            return false;
        var a = DateTime.SpecifyKind(gravado.Value, DateTimeKind.Utc);
        var b = DateTime.SpecifyKind(recebido.Value, DateTimeKind.Utc);
        return Math.Abs((a - b).TotalMilliseconds) <= 500;
    }

    private static PedidoRemoto Mapear(Pedido pedido)
        => PedidoRemoto.De(pedido, pedido.Itens);
}
