namespace AcaiPos.NFe55;

public static class GtinNFe55
{
    public const string SemGtin = "SEM GTIN";

    public static string Emitir(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return SemGtin;

        var limpo = codigo.Trim().ToUpperInvariant();
        if (limpo == SemGtin || Interno(limpo))
            return SemGtin;
        if (limpo.Length is 8 or 12 or 13 or 14 && limpo.All(char.IsDigit))
            return limpo;

        throw new NFe55Exception("GTIN do item inválido.");
    }

    private static bool Interno(string codigo)
    {
        if (codigo.Length is not (8 or 13) || codigo.Any(digito => digito is < '0' or > '9'))
            return false;
        if (codigo[^1] != Digito(codigo[..^1]))
            return false;

        return codigo.Length == 13
            ? codigo.StartsWith("20", StringComparison.Ordinal)
            : codigo.StartsWith('2');
    }

    private static char Digito(string corpo)
    {
        var soma = 0;
        for (var i = 0; i < corpo.Length; i++)
        {
            var peso = (corpo.Length - i) % 2 == 0 ? 1 : 3;
            soma += (corpo[i] - '0') * peso;
        }

        return (char)('0' + (10 - soma % 10) % 10);
    }
}
