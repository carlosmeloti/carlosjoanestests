using AcaiPos.Domain.Etiquetas;

namespace AcaiPos.Api.Dtos;

public sealed class PaginaGestao<T>
{
    public List<T> Itens { get; set; } = [];
    public int Pagina { get; set; }
    public int Tamanho { get; set; }
    public int Total { get; set; }
}

public sealed class CategoriaGestao
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
}

public sealed class ProdutoGestao
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public List<Guid> CategoryIds { get; set; } = [];
    public List<string> CategoryNames { get; set; } = [];
    public decimal SalePrice { get; set; }
    public decimal? CostPrice { get; set; }
    public decimal StockQuantity { get; set; }
    public string UnitOfMeasure { get; set; } = "UN";
    public bool IsActive { get; set; } = true;
    public string Ncm { get; set; } = string.Empty;
    public string Cfop { get; set; } = "5102";
    public int Origem { get; set; }
    public string Csosn { get; set; } = "102";
    public string? Cest { get; set; }
    public string PisCst { get; set; } = "49";
    public string CofinsCst { get; set; } = "49";
    public string IbsCbsCst { get; set; } = "000";
    public string CClassTrib { get; set; } = "000001";
    public string IcmsCst { get; set; } = "40";
    public decimal AliquotaIcms { get; set; }
}

public sealed class ImagemProdutoGestao
{
    public Guid Id { get; set; }
    public int Ordem { get; set; }
    public string Conteudo { get; set; } = string.Empty;
    public bool EhVitrine { get; set; }
}

public sealed class ImagensProdutoGestao
{
    public List<ImagemProdutoGestao> Imagens { get; set; } = [];
}

public sealed class LogoGestao
{
    public string? Logo { get; set; }
}

public sealed class EanGestao
{
    public string Codigo { get; set; } = string.Empty;
    public int Tipo { get; set; }
}

public sealed class FiscalGestao
{
    public int Crt { get; set; } = 1;
    public decimal AliquotaPis { get; set; }
    public decimal AliquotaCofins { get; set; }
    public int EanPadrao { get; set; } = 13;
    public bool GravarMarkup { get; set; }
    public bool MarkupAtivo { get; set; }
    public decimal? Markup { get; set; }
    public List<CrtGestao> Crts { get; set; } = [];
    public List<SituacaoGestao> Situacoes { get; set; } = [];
}

public sealed class CrtGestao
{
    public int Codigo { get; set; }
    public string Descricao { get; set; } = string.Empty;
}

public sealed class SituacaoGestao
{
    public string Tipo { get; set; } = string.Empty;
    public string Codigo { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
}

public sealed class ClienteGestao
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefone { get; set; }
    public string? TelefoneSecundario { get; set; }
}

public sealed class ListaEtiquetasGestao
{
    public string NomeLoja { get; set; } = string.Empty;
    public List<ModeloEtiquetaGestao> Itens { get; set; } = [];
}

public sealed class ModeloEtiquetaGestao
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int LarguraMm { get; set; }
    public int AlturaMm { get; set; }
    public int Colunas { get; set; } = 1;
    public int Linhas { get; set; } = 1;
    public decimal EspacoEntreColunasMm { get; set; }
    public decimal EspacoEntreLinhasMm { get; set; }
    public int LarguraPapelMm { get; set; }
    public AlinhamentoHorizontal PosicaoNoPapel { get; set; } = AlinhamentoHorizontal.Esquerda;
    public bool Padrao { get; set; }
    public List<ElementoEtiquetaGestao> Elementos { get; set; } = [];
}

public sealed class ElementoEtiquetaGestao
{
    public PropriedadeEtiqueta Propriedade { get; set; }
    public decimal Xmm { get; set; }
    public decimal Ymm { get; set; }
    public decimal LarguraMm { get; set; }
    public decimal AlturaMm { get; set; }
    public AlinhamentoHorizontal Horizontal { get; set; } = AlinhamentoHorizontal.Esquerda;
    public AlinhamentoVertical Vertical { get; set; } = AlinhamentoVertical.Meio;
}

public sealed class FornecedorGestao
{
    public Guid Id { get; set; }
    public string Cnpj { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string? Fantasia { get; set; }
    public string? InscricaoEstadual { get; set; }
    public string? Endereco { get; set; }
    public string? Bairro { get; set; }
    public string? Municipio { get; set; }
    public string? Uf { get; set; }
    public string? Cep { get; set; }
    public string? Telefone { get; set; }
}
