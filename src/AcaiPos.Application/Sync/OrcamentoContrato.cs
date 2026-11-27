namespace AcaiPos.Application.Sync;

public sealed class CatalogoHub
{
    public List<CategoriaHub> Categorias { get; set; } = [];
    public List<ProdutoHub> Produtos { get; set; } = [];
    public List<FormaHub> FormasPagamento { get; set; } = [];
}

public sealed class CategoriaHub
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ProdutoHub
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public List<Guid> CategoryIds { get; set; } = [];
    public decimal SalePrice { get; set; }
    public decimal StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ImagemVitrine { get; set; }
    public bool TemImagem => !string.IsNullOrWhiteSpace(ImagemVitrine);
}

public sealed class FormaHub
{
    public Guid Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public int Ordem { get; set; }
    public bool IsEnable { get; set; } = true;
}

public sealed class OrcamentoRemoto
{
    public Guid Id { get; set; }
    public Guid? ClienteId { get; set; }
    public string? ClienteNome { get; set; }
    public Guid? VendedorId { get; set; }
    public string? VendedorNome { get; set; }
    public Guid? FormaPagamentoId { get; set; }
    public string? FormaPagamentoDescricao { get; set; }
    public DateTime CriadoEm { get; set; }
    public string Situacao { get; set; } = "Aberto";
    public List<ItemOrcamentoRemoto> Itens { get; set; } = [];
}

public sealed class SessaoPedido
{
    public string Username { get; set; } = string.Empty;
    public string Pin { get; set; } = string.Empty;
}

public sealed class SessaoHub
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Papel { get; set; } = "Operator";
    public List<string> Permissoes { get; set; } = [];
}

public sealed class ItemOrcamentoRemoto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
}
