namespace AcaiPos.Domain.Etiquetas;

public enum AlinhamentoHorizontal
{
    Esquerda = 0,
    Centro = 1,
    Direita = 2
}

public enum AlinhamentoVertical
{
    Topo = 0,
    Meio = 1,
    Fundo = 2
}

public readonly record struct CaixaModelo(
    PropriedadeEtiqueta Propriedade,
    decimal X,
    decimal Y,
    decimal Largura,
    decimal Altura,
    AlinhamentoHorizontal Horizontal = AlinhamentoHorizontal.Esquerda,
    AlinhamentoVertical Vertical = AlinhamentoVertical.Meio);

public enum PropriedadeEtiqueta
{
    Nome = 1,
    Preco = 2,
    Sku = 3,
    EanTexto = 4,
    CodigoBarras = 5,
    Unidade = 6,
    NomeLoja = 7,
    Logo = 8
}

public static class PropriedadeEtiquetaRotulo
{
    public static string Rotulo(this PropriedadeEtiqueta propriedade) => propriedade switch
    {
        PropriedadeEtiqueta.Nome => "Nome",
        PropriedadeEtiqueta.Preco => "Preço",
        PropriedadeEtiqueta.Sku => "SKU",
        PropriedadeEtiqueta.EanTexto => "EAN",
        PropriedadeEtiqueta.CodigoBarras => "Código de barras",
        PropriedadeEtiqueta.Unidade => "Unidade",
        PropriedadeEtiqueta.NomeLoja => "Nome da loja",
        PropriedadeEtiqueta.Logo => "Logo",
        _ => "Propriedade"
    };

    public static bool Conhecida(PropriedadeEtiqueta propriedade)
        => Enum.IsDefined(propriedade);
}
