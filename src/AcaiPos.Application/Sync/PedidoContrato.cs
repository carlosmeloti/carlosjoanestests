using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Sync;

public sealed class PedidoRemoto
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public CanalPedido Canal { get; set; }
    public string? NomePlataforma { get; set; }
    public string? IdExterno { get; set; }
    public string Numero { get; set; } = string.Empty;
    public StatusPedido Status { get; set; }
    public TipoEntregaPedido TipoEntrega { get; set; }
    public Guid? ClienteId { get; set; }
    public string? ClienteNome { get; set; }
    public Guid? VendedorId { get; set; }
    public string? VendedorNome { get; set; }
    public string? Telefone { get; set; }
    public string? Endereco { get; set; }
    public string? Observacao { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Desconto { get; set; }
    public decimal Acrescimo { get; set; }
    public decimal Total { get; set; }
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
    public SituacaoPagamentoPedido Pagamento { get; set; }
    public Guid? SaleId { get; set; }
    public string? Ticket { get; set; }
    public Guid? CashRegisterId { get; set; }
    public int? IndiceCiclo { get; set; }
    public int? DiaCiclo { get; set; }
    public bool EnvioPendente { get; set; }
    public bool PendenteHub { get; set; }
    public string? MotivoCancelamento { get; set; }
    public bool LevaMaquineta { get; set; }
    public MomentoPix MomentoPix { get; set; }
    public EstadoCobrancaPix CobrancaPix { get; set; }
    public string? ReferenciaPix { get; set; }
    public DateTime CriadoEm { get; set; }
    public DateTime? FinalizadoEm { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<PedidoItemRemoto> Itens { get; set; } = [];

    public static PedidoRemoto De(Pedido pedido, IEnumerable<PedidoItem> itens)
        => new()
        {
            Id = pedido.Id,
            LojaId = pedido.LojaId,
            Canal = pedido.Canal,
            NomePlataforma = pedido.NomePlataforma,
            IdExterno = pedido.IdExterno,
            Numero = pedido.Numero,
            Status = pedido.Status,
            TipoEntrega = pedido.TipoEntrega,
            ClienteId = pedido.ClienteId,
            ClienteNome = pedido.ClienteNome,
            VendedorId = pedido.VendedorId,
            VendedorNome = pedido.VendedorNome,
            Telefone = pedido.Telefone,
            Endereco = pedido.Endereco,
            Observacao = pedido.Observacao,
            Subtotal = pedido.Subtotal,
            Desconto = pedido.Desconto,
            Acrescimo = pedido.Acrescimo,
            Total = pedido.Total,
            FormaPagamentoId = pedido.FormaPagamentoId,
            FormaPagamentoDescricao = pedido.FormaPagamentoDescricao,
            Pagamento = pedido.Pagamento,
            SaleId = pedido.SaleId,
            Ticket = pedido.Ticket,
            CashRegisterId = pedido.CashRegisterId,
            EnvioPendente = pedido.EnvioPendente,
            PendenteHub = pedido.PendenteHub,
            MotivoCancelamento = pedido.MotivoCancelamento,
            LevaMaquineta = pedido.LevaMaquineta,
            MomentoPix = pedido.MomentoPix,
            CobrancaPix = pedido.CobrancaPix,
            ReferenciaPix = pedido.ReferenciaPix,
            CriadoEm = pedido.CriadoEm,
            FinalizadoEm = pedido.FinalizadoEm,
            UpdatedAt = pedido.UpdatedAt,
            Itens = itens.Select(item => new PedidoItemRemoto
            {
                Id = item.Id,
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount,
                Observacao = item.Observacao
            }).ToList()
        };
}

public sealed class PedidoItemRemoto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Observacao { get; set; }
}

public sealed class AtualizacaoPedido
{
    public DateTime UpdatedAt { get; set; }
}

public sealed class ItensPedido
{
    public DateTime UpdatedAt { get; set; }
    public decimal Desconto { get; set; }
    public decimal Acrescimo { get; set; }
    public List<PedidoItemRemoto> Itens { get; set; } = [];
    public bool AtualizarEntrega { get; set; }
    public TipoEntregaPedido TipoEntrega { get; set; }
    public string? Endereco { get; set; }
    public string? Telefone { get; set; }
    public string? Observacao { get; set; }
    public string? ClienteNome { get; set; }
    public bool AtualizarForma { get; set; }
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
}

public sealed class AjusteAlteracaoPedido
{
    public StatusPedido? AlteracaoApartirDe { get; set; }
}

public sealed class DestinoPedido
{
    public DateTime UpdatedAt { get; set; }
    public StatusPedido Status { get; set; }
}

public sealed class CancelamentoPedido
{
    public DateTime UpdatedAt { get; set; }
    public string Motivo { get; set; } = string.Empty;
}

public sealed class FormaPedido
{
    public DateTime UpdatedAt { get; set; }
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
}

public sealed class PedidoWhatsAppLinha
{
    public int VersaoCobranca { get; set; }
    public PedidoRemoto Pedido { get; set; } = new();
}

public sealed class LoteWhatsApp
{
    public List<PedidoWhatsAppLinha> Pedidos { get; set; } = [];
}

public sealed class AcusoWhatsApp
{
    public int VersaoCobranca { get; set; }
}

public sealed class StatusWhatsApp
{
    public StatusPedido Status { get; set; }
}

public sealed class PagamentoPedido
{
    public DateTime UpdatedAt { get; set; }
    public Guid SaleId { get; set; }
    public string Ticket { get; set; } = string.Empty;
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
    public Guid? CashRegisterId { get; set; }
}
