using System.Globalization;

namespace AcaiPos.Application;

/// <summary>
/// Compara texto de busca sem diferenciar maiúsculas nem acentos.
/// </summary>
public static class BuscaTexto
{
    private static readonly CompareInfo Portugues = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;

    public static bool Contem(string? texto, string? termo)
    {
        if (string.IsNullOrWhiteSpace(termo))
            return true;
        if (string.IsNullOrEmpty(texto))
            return false;

        return Portugues.IndexOf(
            texto,
            termo.Trim(),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }
}
