using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Etiquetas;

public readonly record struct RetanguloMm(decimal X, decimal Y, decimal Largura, decimal Altura)
{
    public const decimal Minimo = 2m;

    public static RetanguloMm Criar(decimal x, decimal y, decimal largura, decimal altura, int faceLargura, int faceAltura)
    {
        var retangulo = new RetanguloMm(Arredondar(x), Arredondar(y), Arredondar(largura), Arredondar(altura));
        retangulo.Exigir(faceLargura, faceAltura);
        return retangulo;
    }

    public static RetanguloMm Encaixar(decimal x, decimal y, decimal largura, decimal altura, int faceLargura, int faceAltura)
    {
        var w = Math.Max(Minimo, Math.Min(Arredondar(largura), faceLargura));
        var h = Math.Max(Minimo, Math.Min(Arredondar(altura), faceAltura));
        var px = Math.Max(0m, Arredondar(x));
        var py = Math.Max(0m, Arredondar(y));
        if (px + w > faceLargura)
            px = faceLargura - w;
        if (py + h > faceAltura)
            py = faceAltura - h;
        if (px < 0)
            px = 0;
        if (py < 0)
            py = 0;
        return new RetanguloMm(px, py, w, h);
    }

    public void Exigir(int faceLargura, int faceAltura)
    {
        if (Largura < Minimo || Altura < Minimo)
            throw new DomainException("A caixa precisa de ao menos 2 mm.");
        if (X < 0 || Y < 0 || X + Largura > faceLargura || Y + Altura > faceAltura)
            throw new DomainException("A caixa fica fora da etiqueta.");
    }

    public static decimal Arredondar(decimal valor)
        => decimal.Round(valor, 1, MidpointRounding.AwayFromZero);
}
