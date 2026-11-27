namespace AcaiPos.Domain.Fiscal;

public static class Cnpj
{
    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var digitos = new string(texto.Where(char.IsDigit).ToArray());
        return digitos.Length == 14 ? digitos : null;
    }

    public static bool Valido(string? digitos)
    {
        if (digitos is null || digitos.Length != 14 || digitos.Any(c => !char.IsDigit(c)))
            return false;
        if (digitos.All(c => c == digitos[0]))
            return false;

        return Digito(digitos, 12) == digitos[12] - '0'
            && Digito(digitos, 13) == digitos[13] - '0';
    }

    private static int Digito(string digitos, int tamanho)
    {
        var soma = 0;
        var peso = tamanho - 7;
        for (var i = 0; i < tamanho; i++)
        {
            soma += (digitos[i] - '0') * peso;
            peso = peso == 2 ? 9 : peso - 1;
        }

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
