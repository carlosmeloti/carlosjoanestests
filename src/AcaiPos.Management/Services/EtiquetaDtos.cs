using AcaiPos.Domain.Etiquetas;

namespace AcaiPos.Management.Services;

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
