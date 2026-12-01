using System.Text.RegularExpressions;

namespace AcaiPos.NFe55;

public static partial class CnpjFiscal
{
    public static string Normalizar(string cnpj)
    {
        var texto = (cnpj ?? string.Empty).Trim().ToUpperInvariant();
        if (!Formato().IsMatch(texto))
            throw new NFe55Exception("CNPJ do emitente deve ter 14 caracteres, com os dois últimos numéricos.");

        return texto;
    }

    [GeneratedRegex("^[A-Z0-9]{12}[0-9]{2}$")]
    private static partial Regex Formato();
}
