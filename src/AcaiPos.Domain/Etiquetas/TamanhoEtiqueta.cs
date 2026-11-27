using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Etiquetas;

public static class TamanhoEtiqueta
{
    public static readonly (int Largura, int Altura)[] Lista =
    [
        (40, 25),
        (50, 30),
        (60, 40),
        (80, 50),
        (100, 30),
        (100, 50)
    ];

    public static bool Conhecido(int largura, int altura)
        => Lista.Any(item => item.Largura == largura && item.Altura == altura);

    public static void Exigir(int largura, int altura)
    {
        if (!Conhecido(largura, altura))
            throw new DomainException("Escolha um tamanho de etiqueta da lista.");
    }
}
