using System.Globalization;

namespace AcaiPos.NFe55;

public static class DinheiroNFe55
{
    public static decimal Moeda(decimal valor) =>
        decimal.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static decimal Aliquota(decimal valor) =>
        decimal.Round(valor, 4, MidpointRounding.AwayFromZero);

    public static decimal Quantidade(decimal valor) =>
        decimal.Round(valor, 4, MidpointRounding.AwayFromZero);

    public static decimal Unitario(decimal valor) =>
        decimal.Round(valor, 10, MidpointRounding.AwayFromZero);

    public static string Texto(decimal valor, int casas) =>
        valor.ToString("0." + new string('0', casas), CultureInfo.InvariantCulture);
}
