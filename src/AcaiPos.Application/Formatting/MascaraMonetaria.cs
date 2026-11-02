using System.Globalization;

namespace AcaiPos.Application.Formatting;

/// <summary>
/// Máscara de dinheiro brasileira: os dígitos entram pela direita e o texto sai em reais, com vírgula nos centavos e ponto nos milhares.
/// </summary>
public static class MascaraMonetaria
{
    public const int MaxDigitos = 13;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly long MaxCentavos = (long)Math.Pow(10, MaxDigitos) - 1;

    public static string Formatar(decimal valor)
        => Formatar(ParaCentavos(valor));

    public static string Formatar(long centavos)
    {
        if (centavos < 0)
            centavos = 0;
        if (centavos > MaxCentavos)
            centavos = MaxCentavos;

        return (centavos / 100m).ToString("N2", PtBr);
    }

    public static bool TentarInterpretar(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return false;

        var trimmed = texto.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Number, PtBr, out valor)
            || decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
    }

    public static string AcrescentarDigito(string? atual, char digito, bool substituir)
    {
        if (!char.IsDigit(digito))
            return string.IsNullOrEmpty(atual) ? Formatar(0) : atual;

        var baseCentavos = substituir ? 0 : CentavosDe(atual);
        if (baseCentavos > (MaxCentavos - (digito - '0')) / 10)
            return Formatar(baseCentavos);

        return Formatar(baseCentavos * 10 + (digito - '0'));
    }

    public static string Apagar(string? atual, bool substituir, bool permiteVazio)
    {
        if (substituir || CentavosDe(atual) == 0)
            return permiteVazio ? string.Empty : Formatar(0);

        var proximo = CentavosDe(atual) / 10;
        if (proximo == 0 && permiteVazio)
            return string.Empty;

        return Formatar(proximo);
    }

    /// <summary>
    /// Converte um texto colado. Número com vírgula entra como valor brasileiro; com ponto e sem vírgula, como valor invariante; só dígitos entram como centavos.
    /// </summary>
    public static string? Colar(string? texto, bool permiteVazio)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return permiteVazio ? string.Empty : Formatar(0);

        var trimmed = texto.Trim()
            .Replace("R$", "", StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (trimmed.Length == 0)
            return permiteVazio ? string.Empty : Formatar(0);

        if (trimmed.All(char.IsDigit))
        {
            var digitos = trimmed.Length > MaxDigitos ? trimmed[^MaxDigitos..] : trimmed;
            return Formatar(long.Parse(digitos, CultureInfo.InvariantCulture));
        }

        if (trimmed.Contains(','))
        {
            if (!decimal.TryParse(trimmed, NumberStyles.Number, PtBr, out var valor))
                return null;

            return Formatar(valor);
        }

        if (trimmed.Contains('.')
            && decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariante))
            return Formatar(invariante);

        return null;
    }

    private static long CentavosDe(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
            return 0;

        long centavos = 0;
        foreach (var caractere in texto)
        {
            if (!char.IsDigit(caractere))
                continue;

            if (centavos > (MaxCentavos - (caractere - '0')) / 10)
                return MaxCentavos;

            centavos = centavos * 10 + (caractere - '0');
        }

        return centavos;
    }

    private static long ParaCentavos(decimal valor)
    {
        if (valor <= 0)
            return 0;

        var centavos = decimal.Round(valor * 100m, 0, MidpointRounding.AwayFromZero);
        if (centavos >= MaxCentavos)
            return MaxCentavos;

        return (long)centavos;
    }
}
