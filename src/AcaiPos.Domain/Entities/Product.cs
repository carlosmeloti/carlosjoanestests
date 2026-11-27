using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public class Product : AuditableEntity
{
    private readonly List<ProductCategory> _categories = [];

    public string Name { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public string? Barcode { get; private set; }
    public decimal SalePrice { get; private set; }
    public decimal? CostPrice { get; private set; }
    public decimal StockQuantity { get; private set; }
    public string UnitOfMeasure { get; private set; } = "UN";
    public string Ncm { get; private set; } = string.Empty;
    public string Cfop { get; private set; } = "5102";
    public int Origem { get; private set; }
    public string Csosn { get; private set; } = "102";
    public string? Cest { get; private set; }
    public string PisCst { get; private set; } = "49";
    public string CofinsCst { get; private set; } = "49";
    public string IbsCbsCst { get; private set; } = "000";
    public string CClassTrib { get; private set; } = "000001";
    public string IcmsCst { get; private set; } = "40";
    public decimal AliquotaIcms { get; private set; }
    public bool IsActive { get; private set; } = true;

    public IReadOnlyCollection<ProductCategory> Categories => _categories;
    public IReadOnlyCollection<Guid> CategoryIds => _categories.Select(link => link.CategoryId).ToList();

    private Product()
    {
    }

    public static Product Create(
        string name,
        string? sku,
        IReadOnlyCollection<Guid> categoryIds,
        decimal salePrice,
        string? barcode = null,
        decimal? costPrice = null,
        decimal stockQuantity = 0,
        string unitOfMeasure = "UN",
        string? ncm = null,
        string cfop = "5102",
        int origem = 0,
        string csosn = "102",
        string? cest = null,
        string pisCst = "49",
        string cofinsCst = "49",
        string ibsCbsCst = "000",
        string cClassTrib = "000001",
        string icmsCst = "40",
        decimal aliquotaIcms = 0)
    {
        if (stockQuantity < 0)
            throw new DomainException("Estoque não pode ser negativo.");

        var product = new Product
        {
            Name = ExigirNome(name),
            Sku = NormalizarSku(sku),
            Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(),
            SalePrice = ExigirPrecoVenda(salePrice),
            CostPrice = costPrice.HasValue ? decimal.Round(costPrice.Value, 2) : null,
            StockQuantity = stockQuantity,
            UnitOfMeasure = string.IsNullOrWhiteSpace(unitOfMeasure) ? "UN" : unitOfMeasure.Trim().ToUpperInvariant(),
            IsActive = true
        };

        product.DefinirDadosFiscais(ncm, cfop, origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib, icmsCst, aliquotaIcms);
        product.SetCategories(categoryIds);
        return product;
    }

    public void Update(
        string name,
        string? sku,
        IReadOnlyCollection<Guid> categoryIds,
        decimal salePrice,
        string? barcode,
        decimal? costPrice,
        string unitOfMeasure,
        bool isActive,
        string? ncm = null,
        string? cfop = null,
        int? origem = null,
        string? csosn = null,
        string? cest = null,
        string? pisCst = null,
        string? cofinsCst = null,
        string? ibsCbsCst = null,
        string? cClassTrib = null,
        string? icmsCst = null,
        decimal aliquotaIcms = 0,
        bool atualizarDadosFiscais = false)
    {
        Name = ExigirNome(name);
        Sku = NormalizarSku(sku);
        SalePrice = ExigirPrecoVenda(salePrice);
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        CostPrice = costPrice.HasValue ? decimal.Round(costPrice.Value, 2) : null;
        UnitOfMeasure = string.IsNullOrWhiteSpace(unitOfMeasure) ? "UN" : unitOfMeasure.Trim().ToUpperInvariant();
        IsActive = isActive;
        if (atualizarDadosFiscais)
            DefinirDadosFiscais(ncm, cfop, origem ?? Origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib, icmsCst, aliquotaIcms);
        SetCategories(categoryIds);
        MarkUpdated();
    }

    public void LiberarReferencia()
    {
        Sku = string.Empty;
        MarkUpdated();
    }

    public void DefinirPrecoVenda(decimal salePrice)
    {
        SalePrice = ExigirPrecoVenda(salePrice);
        MarkUpdated();
    }

    public void DefinirDadosFiscais(
        string? ncm,
        string? cfop,
        int origem,
        string? csosn,
        string? cest,
        string? pisCst,
        string? cofinsCst,
        string? ibsCbsCst = null,
        string? cClassTrib = null,
        string? icmsCst = null,
        decimal aliquotaIcms = 0)
    {
        var dados = DadosFiscaisProduto.Normalizar(ncm, cfop, origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib, icmsCst, aliquotaIcms);
        Ncm = dados.Ncm;
        Cfop = dados.Cfop;
        Origem = dados.Origem;
        Csosn = dados.Csosn;
        Cest = dados.Cest;
        PisCst = dados.PisCst;
        CofinsCst = dados.CofinsCst;
        IbsCbsCst = dados.IbsCbsCst;
        CClassTrib = dados.CClassTrib;
        IcmsCst = dados.IcmsCst;
        AliquotaIcms = dados.AliquotaIcms;
    }

    public void SetCategories(IEnumerable<Guid> categoryIds)
    {
        var ids = categoryIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        foreach (var link in _categories.Where(link => !ids.Contains(link.CategoryId)).ToList())
            _categories.Remove(link);

        foreach (var id in ids)
        {
            if (_categories.All(link => link.CategoryId != id))
                _categories.Add(ProductCategory.Create(Id, id));
        }
    }

    public void RedefinirCategorias(IReadOnlyCollection<Guid> categoryIds)
    {
        _categories.Clear();
        SetCategories(categoryIds);
    }

    public void AdjustStock(decimal quantityDelta)
    {
        var newQuantity = StockQuantity + quantityDelta;
        if (newQuantity < 0)
            throw new DomainException($"Estoque insuficiente para {Name}.");

        StockQuantity = newQuantity;
        MarkUpdated();
    }

    /// <summary>
    /// Soma o delta de um movimento aceito na nuvem, mesmo que o saldo fique negativo, e atualiza a data do produto.
    /// </summary>
    public void AplicarDeltaEspelho(decimal quantityDelta)
    {
        StockQuantity += quantityDelta;
        MarkUpdated();
    }

    /// <summary>
    /// Grava o saldo vindo da descida sem alterar a trilha do catálogo.
    /// </summary>
    public void AplicarSaldoRecebido(decimal quantidade)
    {
        StockQuantity = quantidade;
    }

    private static string ExigirNome(string? name)
    {
        var nome = (name ?? string.Empty).Trim();
        if (nome.Length < 3)
            throw new DomainException("Nome do produto deve ter ao menos 3 caracteres.");

        return nome;
    }

    private static string NormalizarSku(string? sku)
        => string.IsNullOrWhiteSpace(sku) ? string.Empty : sku.Trim().ToUpperInvariant();

    private static decimal ExigirPrecoVenda(decimal salePrice)
    {
        if (salePrice <= 0)
            throw new DomainException("Informe o preço de venda.");

        return decimal.Round(salePrice, 2);
    }
}
