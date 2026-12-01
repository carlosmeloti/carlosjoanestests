namespace AcaiPos.NFe55;

public static class SerieNFe55
{
    public const int Minima = 0;
    public const int Maxima = 889;

    public static int Validar(int serie)
    {
        if (serie < Minima || serie > Maxima)
            throw new NFe55Exception("A série da NF-e 55 deve ficar entre 000 e 889.");

        return serie;
    }
}
