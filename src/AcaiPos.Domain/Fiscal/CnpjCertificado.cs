namespace AcaiPos.Domain.Fiscal;

public static class CnpjCertificado
{
    public const string Oid = "2.16.76.1.3.3";

    public static string? DeTexto(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var indice = texto.IndexOf(Oid, StringComparison.Ordinal);
        if (indice >= 0)
        {
            var junto = PrimeiroValido(texto[indice..]);
            if (junto is not null)
                return junto;
        }

        return PrimeiroValido(texto);
    }

    private static string? PrimeiroValido(string texto)
    {
        for (var i = 0; i + 14 <= texto.Length; i++)
        {
            if (!char.IsDigit(texto[i]))
                continue;

            var candidato = texto.Substring(i, 14);
            if (!candidato.All(char.IsDigit))
                continue;
            if (Cnpj.Valido(candidato))
                return candidato;

            i += 13;
        }

        return null;
    }
}
