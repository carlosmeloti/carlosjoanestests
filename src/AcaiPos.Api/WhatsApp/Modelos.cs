namespace AcaiPos.Api.WhatsApp;

public sealed class PedidoCanal
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string IdExterno { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string? WaId { get; set; }
    public string TokenPagina { get; set; } = string.Empty;
    public Guid? ClienteId { get; set; }
    public string? ClienteNome { get; set; }
    public string? Telefone { get; set; }
    public int TipoEntrega { get; set; }
    public string? Endereco { get; set; }
    public string? Observacao { get; set; }
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
    public int MomentoPix { get; set; }
    public int CobrancaPix { get; set; }
    public bool LevaMaquineta { get; set; }
    public string? ReferenciaPix { get; set; }
    public string? PayloadPix { get; set; }
    public DateTime? PixExpiraEm { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Desconto { get; set; }
    public decimal Acrescimo { get; set; }
    public decimal Total { get; set; }
    public int StatusEspelho { get; set; }
    public int VersaoCobranca { get; set; }
    public int VersaoDistribuida { get; set; }
    public DateTime? DistribuidoEm { get; set; }
    public DateTime CriadoEm { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ItemPedidoCanal> Itens { get; set; } = [];
}

public sealed class ItemPedidoCanal
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Observacao { get; set; }
}

public sealed class MensagemWhatsApp
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public string WaId { get; set; } = string.Empty;
    public string Conteudo { get; set; } = string.Empty;
    public DateTime CriadoEm { get; set; }
}

public sealed class SessaoWhatsApp
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string WaId { get; set; } = string.Empty;
    public string Estado { get; set; } = "inicio";
    public string Rascunho { get; set; } = "{}";
    public string TokenLink { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public sealed class NumeroWhatsApp
{
    public string PhoneNumberId { get; set; } = string.Empty;
    public Guid LojaId { get; set; }
    public string? DisplayNumber { get; set; }
}
