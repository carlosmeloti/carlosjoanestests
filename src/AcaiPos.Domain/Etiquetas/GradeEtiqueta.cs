using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Etiquetas;

public readonly record struct CelulaEtiqueta(int Indice, int Pagina, int Coluna, int Linha, decimal OrigemXmm, decimal OrigemYmm);

public static class GradeEtiqueta
{
    public static decimal LarguraPagina(decimal larguraFace, int colunas, decimal espacoColunas)
    {
        Exigir(colunas, 1, espacoColunas, 0);
        return colunas * larguraFace + (colunas - 1) * espacoColunas;
    }

    public static decimal AlturaPagina(decimal alturaFace, int linhas, decimal espacoLinhas)
    {
        Exigir(1, linhas, 0, espacoLinhas);
        return linhas * alturaFace + (linhas - 1) * espacoLinhas;
    }

    public static IReadOnlyList<CelulaEtiqueta> Encaixar(
        int faces,
        decimal larguraFace,
        decimal alturaFace,
        int colunas,
        int linhas,
        decimal espacoColunas,
        decimal espacoLinhas)
    {
        Exigir(colunas, linhas, espacoColunas, espacoLinhas);
        if (faces < 0)
            throw new DomainException("A quantidade de etiquetas não pode ser negativa.");

        var porPagina = colunas * linhas;
        var lista = new List<CelulaEtiqueta>(faces);
        for (var indice = 0; indice < faces; indice++)
        {
            var naPagina = indice % porPagina;
            var coluna = naPagina % colunas;
            var linha = naPagina / colunas;
            lista.Add(new CelulaEtiqueta(
                indice,
                indice / porPagina,
                coluna,
                linha,
                coluna * (larguraFace + espacoColunas),
                linha * (alturaFace + espacoLinhas)));
        }

        return lista;
    }

    public const decimal EspacoMaximoMm = 40m;
    public const int PapelMaximoMm = 220;
    public const int ColunasMaximas = 8;

    public static decimal LarguraNoPapel(decimal larguraFileira, int larguraPapel)
        => larguraPapel <= 0 ? larguraFileira : larguraPapel;

    public static bool CabeNoPapel(decimal larguraFace, int colunas, decimal espacoColunas, int larguraPapel)
        => larguraPapel <= 0 || LarguraPagina(larguraFace, colunas, espacoColunas) <= larguraPapel;

    public static decimal OrigemNoPapel(decimal larguraFileira, int larguraPapel, AlinhamentoHorizontal posicao)
    {
        var sobra = LarguraNoPapel(larguraFileira, larguraPapel) - larguraFileira;
        if (sobra <= 0)
            return 0;
        return posicao switch
        {
            AlinhamentoHorizontal.Centro => decimal.Round(sobra / 2m, 1, MidpointRounding.AwayFromZero),
            AlinhamentoHorizontal.Direita => sobra,
            _ => 0
        };
    }

    public static decimal AvancoMm(decimal alturaFace, decimal espacoLinhas)
        => alturaFace + espacoLinhas;

    public static void ExigirMidiaDesteCorte(int colunas, int linhas, decimal espacoColunas, decimal espacoLinhas)
    {
        if (colunas < 1 || colunas > ColunasMaximas)
            throw new DomainException("As colunas ficam entre 1 e 8.");
        if (linhas != 1)
            throw new DomainException("A quantidade de fileiras vem da impressão.");
        if (espacoColunas < 0 || espacoColunas > EspacoMaximoMm || espacoLinhas < 0 || espacoLinhas > EspacoMaximoMm)
            throw new DomainException("O espaço entre etiquetas fica entre 0 e 40 mm.");
    }

    public static void ExigirPapel(int larguraFace, int larguraPapel, AlinhamentoHorizontal posicao)
    {
        if (!Enum.IsDefined(posicao))
            throw new DomainException("Escolha a posição da etiqueta no papel.");
        if (larguraPapel < 0 || larguraPapel > PapelMaximoMm)
            throw new DomainException("A largura do papel fica entre 0 e 220 mm.");
        if (larguraPapel > 0 && larguraPapel < larguraFace)
            throw new DomainException("A largura do papel precisa cobrir a etiqueta.");
    }

    private static void Exigir(int colunas, int linhas, decimal espacoColunas, decimal espacoLinhas)
    {
        if (colunas < 1 || linhas < 1)
            throw new DomainException("A mídia precisa de ao menos uma etiqueta.");
        if (espacoColunas < 0 || espacoLinhas < 0)
            throw new DomainException("O espaço entre etiquetas não pode ser negativo.");
    }
}
