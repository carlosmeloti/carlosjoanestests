using System.Globalization;
using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Fiscal;

public static class GeradorEan
{
    public const int Ean8 = 8;
    public const int Ean13 = 13;

    private const long CapacidadeEan13 = 10_000_000_000L;
    private const long CapacidadeEan8 = 1_000_000L;

    public static bool TipoAceito(int tipo) => tipo is Ean8 or Ean13;

    public static string Montar(int tipo, long sequencia)
    {
        var corpo = Corpo(tipo, sequencia);
        return corpo + Digito(corpo);
    }

    public static bool EhInterno(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return false;

        var limpo = codigo.Trim();
        if (limpo.Length is not (Ean8 or Ean13) || limpo.Any(digito => digito is < '0' or > '9'))
            return false;
        if (limpo[^1] != Digito(limpo[..^1]))
            return false;

        return limpo.Length == Ean13
            ? limpo.StartsWith("20", StringComparison.Ordinal)
            : limpo.StartsWith('2');
    }

    public static char Digito(string corpo)
    {
        if (corpo.Length == 0 || corpo.Any(digito => digito is < '0' or > '9'))
            throw new DomainException("O corpo do EAN deve ter só dígitos.");

        var soma = 0;
        for (var i = 0; i < corpo.Length; i++)
        {
            var peso = (corpo.Length - i) % 2 == 0 ? 1 : 3;
            soma += (corpo[i] - '0') * peso;
        }

        return (char)('0' + (10 - soma % 10) % 10);
    }

    private static string Corpo(int tipo, long sequencia)
    {
        if (tipo == Ean13)
        {
            if (sequencia < 0 || sequencia >= CapacidadeEan13)
                throw new DomainException("A faixa de EAN-13 interno esgotou.");

            return "20" + sequencia.ToString("D10", CultureInfo.InvariantCulture);
        }

        if (tipo == Ean8)
        {
            if (sequencia < 0 || sequencia >= CapacidadeEan8)
                throw new DomainException("A faixa de EAN-8 interno esgotou.");

            return "2" + sequencia.ToString("D6", CultureInfo.InvariantCulture);
        }

        throw new DomainException("O tipo de EAN deve ser 8 ou 13.");
    }
}
