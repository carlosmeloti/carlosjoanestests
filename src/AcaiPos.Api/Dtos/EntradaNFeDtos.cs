namespace AcaiPos.Api.Dtos;

public sealed class PreviaEntradaPedido
{
    public string Xml { get; set; } = string.Empty;
}

public sealed class PreviaEntradaResposta
{
    public Guid? EntradaId { get; set; }
    public string Situacao { get; set; } = string.Empty;
    public string? Mensagem { get; set; }
    public bool PodeConfirmar { get; set; }
    public bool PodeCancelar { get; set; }
    public string Chave { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string Serie { get; set; } = string.Empty;
    public DateTime Emissao { get; set; }
    public decimal Total { get; set; }
    public string EmitenteNome { get; set; } = string.Empty;
    public string EmitenteCnpj { get; set; } = string.Empty;
    public string DestinatarioNome { get; set; } = string.Empty;
    public string DestinatarioDocumento { get; set; } = string.Empty;
    public List<ItemPreviaEntrada> Itens { get; set; } = [];
}

public sealed class ItemPreviaEntrada
{
    public int Numero { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
    public string? CodigoBarras { get; set; }
    public string Unidade { get; set; } = "UN";
    public bool Fracionado { get; set; }
    public decimal Quantidade { get; set; }
    public decimal CustoUnitario { get; set; }
    public string Ncm { get; set; } = string.Empty;
    public string? Cest { get; set; }
    public int Origem { get; set; }
    public string Situacao { get; set; } = string.Empty;
    public bool Duplicado { get; set; }
    public bool Receber { get; set; }
    public Guid? ProductId { get; set; }
    public string? ProdutoNome { get; set; }
    public decimal? PrecoVendaLoja { get; set; }
    public decimal? CustoLoja { get; set; }
    public ImpostoPreviaEntrada Icms { get; set; } = new();
    public ImpostoPreviaEntrada Ipi { get; set; } = new();
    public ImpostoPreviaEntrada Pis { get; set; } = new();
    public ImpostoPreviaEntrada Cofins { get; set; } = new();
}

public sealed class ImpostoPreviaEntrada
{
    public string? Cst { get; set; }
    public decimal Base { get; set; }
    public decimal Aliquota { get; set; }
    public decimal Valor { get; set; }
}

public sealed class ProdutoBuscaEntrada
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? CodigoBarras { get; set; }
    public decimal PrecoVenda { get; set; }
    public string? CodigoFornecedorVinculado { get; set; }
}

public sealed class ConfirmarEntradaPedido
{
    public string Xml { get; set; } = string.Empty;
    public List<ItemConfirmacaoEntrada> Itens { get; set; } = [];
}

public sealed class ItemConfirmacaoEntrada
{
    public int Numero { get; set; }
    public bool Receber { get; set; }
    public decimal Quantidade { get; set; }
    public decimal CustoUnitario { get; set; }
    public decimal? PrecoVenda { get; set; }
    public bool AtualizarPreco { get; set; }
    public bool AtualizarCusto { get; set; }
    public Guid? ProductId { get; set; }
    public string? Nome { get; set; }
    public string? Unidade { get; set; }
    public string? CodigoBarras { get; set; }
    public string? Ncm { get; set; }
    public string? Cest { get; set; }
    public int Origem { get; set; }
    public string? Referencia { get; set; }
}

public sealed class ConfirmacaoEntradaResposta
{
    public Guid EntradaId { get; set; }
    public string Mensagem { get; set; } = string.Empty;
}
