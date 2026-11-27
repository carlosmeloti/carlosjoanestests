using AcaiPos.Domain.Common;
using AcaiPos.Domain.Etiquetas;

namespace AcaiPos.Domain.Entities;

public sealed class ModeloEtiqueta : Entity
{
    private readonly List<ElementoEtiqueta> _elementos = [];

    public Guid LojaId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public int LarguraMm { get; private set; }
    public int AlturaMm { get; private set; }
    public int Colunas { get; private set; } = 1;
    public int Linhas { get; private set; } = 1;
    public decimal EspacoEntreColunasMm { get; private set; }
    public decimal EspacoEntreLinhasMm { get; private set; }
    public int LarguraPapelMm { get; private set; }
    public AlinhamentoHorizontal PosicaoNoPapel { get; private set; } = AlinhamentoHorizontal.Esquerda;
    public bool Padrao { get; private set; }

    public IReadOnlyCollection<ElementoEtiqueta> Elementos => _elementos;

    private ModeloEtiqueta()
    {
    }

    public static ModeloEtiqueta Novo(Guid lojaId, string nome, int largura, int altura, bool padrao)
    {
        TamanhoEtiqueta.Exigir(largura, altura);
        return Criar(lojaId, nome, largura, altura, 1, 1, 0, 0, padrao, DisposicaoInicial(largura, altura));
    }

    public static ModeloEtiqueta Criar(
        Guid lojaId,
        string nome,
        int largura,
        int altura,
        int colunas,
        int linhas,
        decimal espacoColunas,
        decimal espacoLinhas,
        bool padrao,
        IReadOnlyList<CaixaModelo> caixas,
        int larguraPapel = 0,
        AlinhamentoHorizontal posicaoNoPapel = AlinhamentoHorizontal.Esquerda)
    {
        var modelo = new ModeloEtiqueta { LojaId = lojaId };
        modelo.Atualizar(nome, largura, altura, colunas, linhas, espacoColunas, espacoLinhas, padrao, caixas, larguraPapel, posicaoNoPapel);
        return modelo;
    }

    public void Atualizar(
        string nome,
        int largura,
        int altura,
        int colunas,
        int linhas,
        decimal espacoColunas,
        decimal espacoLinhas,
        bool padrao,
        IReadOnlyList<CaixaModelo> caixas,
        int larguraPapel = 0,
        AlinhamentoHorizontal posicaoNoPapel = AlinhamentoHorizontal.Esquerda)
    {
        if (LojaId == Guid.Empty)
            throw new DomainException("Loja do modelo é obrigatória.");

        var texto = (nome ?? string.Empty).Trim();
        if (texto.Length is < 1 or > 60)
            throw new DomainException("Nome do modelo é obrigatório.");

        var espaco = decimal.Round(espacoLinhas, 1, MidpointRounding.AwayFromZero);
        var entreColunas = decimal.Round(espacoColunas, 1, MidpointRounding.AwayFromZero);
        TamanhoEtiqueta.Exigir(largura, altura);
        GradeEtiqueta.ExigirMidiaDesteCorte(colunas, linhas, entreColunas, espaco);
        GradeEtiqueta.ExigirPapel(largura, larguraPapel, posicaoNoPapel);

        Nome = texto;
        LarguraMm = largura;
        AlturaMm = altura;
        Colunas = colunas;
        Linhas = linhas;
        EspacoEntreColunasMm = entreColunas;
        EspacoEntreLinhasMm = espaco;
        LarguraPapelMm = larguraPapel;
        PosicaoNoPapel = posicaoNoPapel;
        Padrao = padrao;
        Substituir(caixas);
    }

    public void DefinirPadrao(bool padrao) => Padrao = padrao;

    public static IReadOnlyList<CaixaModelo> DisposicaoInicial(int largura, int altura)
    {
        const decimal margem = 1m;
        const decimal folga = 1m;
        var larguraCaixa = largura - 2 * margem;
        var nomeAltura = Math.Max(4m, decimal.Round(altura * 0.26m, 1, MidpointRounding.AwayFromZero));
        var precoAltura = Math.Max(4m, decimal.Round(altura * 0.22m, 1, MidpointRounding.AwayFromZero));
        var barrasAltura = altura - margem * 2 - folga * 2 - nomeAltura - precoAltura;
        if (barrasAltura < RetanguloMm.Minimo)
        {
            nomeAltura = 4m;
            precoAltura = 4m;
            barrasAltura = altura - margem * 2 - folga * 2 - nomeAltura - precoAltura;
        }

        var y = margem;
        var nome = new CaixaModelo(PropriedadeEtiqueta.Nome, margem, y, larguraCaixa, nomeAltura);
        y += nomeAltura + folga;
        var barras = new CaixaModelo(PropriedadeEtiqueta.CodigoBarras, margem, y, larguraCaixa, barrasAltura, AlinhamentoHorizontal.Centro);
        y += barrasAltura + folga;
        var preco = new CaixaModelo(PropriedadeEtiqueta.Preco, margem, y, larguraCaixa, precoAltura, AlinhamentoHorizontal.Centro);
        return [nome, barras, preco];
    }

    private void Substituir(IReadOnlyList<CaixaModelo> caixas)
    {
        var vistas = new HashSet<PropriedadeEtiqueta>();
        var novos = new List<ElementoEtiqueta>(caixas.Count);
        foreach (var caixa in caixas)
        {
            if (!PropriedadeEtiquetaRotulo.Conhecida(caixa.Propriedade))
                throw new DomainException("Escolha uma propriedade da etiqueta.");
            if (!Enum.IsDefined(caixa.Horizontal) || !Enum.IsDefined(caixa.Vertical))
                throw new DomainException("Escolha o alinhamento do bloco.");
            if (!vistas.Add(caixa.Propriedade))
                throw new DomainException($"A propriedade {caixa.Propriedade.Rotulo()} já está na etiqueta.");

            var retangulo = RetanguloMm.Criar(caixa.X, caixa.Y, caixa.Largura, caixa.Altura, LarguraMm, AlturaMm);
            novos.Add(ElementoEtiqueta.Criar(Id, caixa.Propriedade, retangulo, caixa.Horizontal, caixa.Vertical));
        }

        _elementos.Clear();
        _elementos.AddRange(novos);
    }
}

public sealed class ElementoEtiqueta : Entity
{
    public Guid ModeloId { get; private set; }
    public PropriedadeEtiqueta Propriedade { get; private set; }
    public decimal Xmm { get; private set; }
    public decimal Ymm { get; private set; }
    public decimal LarguraMm { get; private set; }
    public decimal AlturaMm { get; private set; }
    public AlinhamentoHorizontal Horizontal { get; private set; } = AlinhamentoHorizontal.Esquerda;
    public AlinhamentoVertical Vertical { get; private set; } = AlinhamentoVertical.Meio;

    private ElementoEtiqueta()
    {
    }

    public static ElementoEtiqueta Criar(
        Guid modeloId,
        PropriedadeEtiqueta propriedade,
        RetanguloMm retangulo,
        AlinhamentoHorizontal horizontal = AlinhamentoHorizontal.Esquerda,
        AlinhamentoVertical vertical = AlinhamentoVertical.Meio)
        => new()
        {
            ModeloId = modeloId,
            Propriedade = propriedade,
            Xmm = retangulo.X,
            Ymm = retangulo.Y,
            LarguraMm = retangulo.Largura,
            AlturaMm = retangulo.Altura,
            Horizontal = horizontal,
            Vertical = vertical
        };
}
