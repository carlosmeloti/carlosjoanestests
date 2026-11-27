using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public sealed class EntradaNFe : Entity
{
    private readonly List<ItemEntradaNFe> _itens = [];

    public Guid LojaId { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid FornecedorId { get; private set; }
    public Guid? OperadorId { get; private set; }
    public string Chave { get; private set; } = string.Empty;
    public string? ChaveAtiva { get; private set; }
    public string Numero { get; private set; } = string.Empty;
    public string Serie { get; private set; } = string.Empty;
    public DateTime Emissao { get; private set; }
    public decimal Total { get; private set; }
    public SituacaoEntradaNFe Situacao { get; private set; }
    public DateTime RecebidaEm { get; private set; }
    public DateTime? EstornadaEm { get; private set; }
    public IReadOnlyCollection<ItemEntradaNFe> Itens => _itens;

    private EntradaNFe()
    {
    }

    public static EntradaNFe Criar(
        Guid lojaId,
        Guid empresaId,
        Guid fornecedorId,
        Guid? operadorId,
        string chave,
        string numero,
        string serie,
        DateTime emissao,
        decimal total,
        DateTime recebidaEm)
    {
        var digitos = new string((chave ?? string.Empty).Where(char.IsDigit).ToArray());
        if (lojaId == Guid.Empty || empresaId == Guid.Empty || fornecedorId == Guid.Empty)
            throw new DomainException("Loja, empresa e fornecedor da entrada são obrigatórios.");
        if (digitos.Length != 44)
            throw new DomainException("A chave da nota deve ter 44 dígitos.");
        if (string.IsNullOrWhiteSpace(numero))
            throw new DomainException("Número da nota é obrigatório.");

        return new EntradaNFe
        {
            LojaId = lojaId,
            EmpresaId = empresaId,
            FornecedorId = fornecedorId,
            OperadorId = operadorId is null || operadorId == Guid.Empty ? null : operadorId,
            Chave = digitos,
            ChaveAtiva = digitos,
            Numero = Limitar(numero.Trim(), 9),
            Serie = Limitar((serie ?? string.Empty).Trim(), 3),
            Emissao = emissao,
            Total = decimal.Round(total, 2),
            Situacao = SituacaoEntradaNFe.Recebida,
            RecebidaEm = recebidaEm
        };
    }

    public ItemEntradaNFe AdicionarItem(
        int numero,
        string codigoFornecedor,
        string descricao,
        Guid productId,
        decimal quantidade,
        decimal custoUnitario,
        bool produtoCriado,
        bool atualizouPreco,
        bool atualizouCusto,
        decimal? precoAnterior,
        decimal? custoAnterior)
    {
        var item = ItemEntradaNFe.Criar(
            Id,
            numero,
            codigoFornecedor,
            descricao,
            productId,
            quantidade,
            custoUnitario,
            produtoCriado,
            atualizouPreco,
            atualizouCusto,
            precoAnterior,
            custoAnterior);
        _itens.Add(item);
        return item;
    }

    private static string Limitar(string texto, int limite)
        => texto.Length <= limite ? texto : texto[..limite];

    public void Estornar(DateTime quando)
    {
        if (Situacao != SituacaoEntradaNFe.Recebida)
            throw new DomainException("Este recebimento já foi cancelado.");
        Situacao = SituacaoEntradaNFe.Estornada;
        EstornadaEm = quando;
        ChaveAtiva = null;
    }
}

public sealed class ItemEntradaNFe : Entity
{
    public Guid EntradaId { get; private set; }
    public int Numero { get; private set; }
    public string CodigoFornecedor { get; private set; } = string.Empty;
    public string Descricao { get; private set; } = string.Empty;
    public Guid ProductId { get; private set; }
    public decimal Quantidade { get; private set; }
    public decimal CustoUnitario { get; private set; }
    public bool ProdutoCriado { get; private set; }
    public bool AtualizouPreco { get; private set; }
    public bool AtualizouCusto { get; private set; }
    public decimal? PrecoAnterior { get; private set; }
    public decimal? CustoAnterior { get; private set; }

    private ItemEntradaNFe()
    {
    }

    public static ItemEntradaNFe Criar(
        Guid entradaId,
        int numero,
        string codigoFornecedor,
        string descricao,
        Guid productId,
        decimal quantidade,
        decimal custoUnitario,
        bool produtoCriado,
        bool atualizouPreco,
        bool atualizouCusto,
        decimal? precoAnterior,
        decimal? custoAnterior)
    {
        var codigo = (codigoFornecedor ?? string.Empty).Trim();
        if (entradaId == Guid.Empty || productId == Guid.Empty || codigo.Length == 0)
            throw new DomainException("Item da entrada está incompleto.");
        if (quantidade <= 0)
            throw new DomainException($"A quantidade do item {numero} deve ser maior que zero.");

        return new ItemEntradaNFe
        {
            EntradaId = entradaId,
            Numero = numero,
            CodigoFornecedor = codigo.Length <= 60 ? codigo : codigo[..60],
            Descricao = Cortar(string.IsNullOrWhiteSpace(descricao) ? codigo : descricao.Trim(), 120),
            ProductId = productId,
            Quantidade = decimal.Round(quantidade, 3),
            CustoUnitario = decimal.Round(custoUnitario, 2),
            ProdutoCriado = produtoCriado,
            AtualizouPreco = atualizouPreco,
            AtualizouCusto = atualizouCusto,
            PrecoAnterior = precoAnterior is null ? null : decimal.Round(precoAnterior.Value, 2),
            CustoAnterior = custoAnterior is null ? null : decimal.Round(custoAnterior.Value, 2)
        };
    }

    private static string Cortar(string texto, int limite)
        => texto.Length <= limite ? texto : texto[..limite];
}
