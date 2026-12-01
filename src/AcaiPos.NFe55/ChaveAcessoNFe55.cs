using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AcaiPos.NFe55;

public static class ChaveAcessoNFe55
{
    public const int Tamanho = 44;

    public static string GerarCnf(long numero)
    {
        Span<byte> bytes = stackalloc byte[4];
        while (true)
        {
            RandomNumberGenerator.Fill(bytes);
            var valor = BitConverter.ToUInt32(bytes) % 100_000_000;
            var texto = valor.ToString("00000000", CultureInfo.InvariantCulture);
            if (Aceito(texto, numero))
                return texto;
        }
    }

    public static bool Aceito(string cnf, long numero)
    {
        if (cnf is not { Length: 8 } || cnf.Any(c => c is < '0' or > '9'))
            return false;
        if (cnf == "00000000" || cnf.Distinct().Count() == 1)
            return false;

        var numeroOito = numero.ToString("00000000", CultureInfo.InvariantCulture);
        return numero <= 99_999_999 ? cnf != numeroOito : true;
    }

    public static string Montar(int codigoUf, DateTimeOffset dhEmi, string cnpj, int serie, long numero, string cnf)
    {
        var corpo = Corpo(codigoUf, dhEmi, cnpj, serie, numero, cnf);
        return corpo + CalcularDv(corpo).ToString(CultureInfo.InvariantCulture);
    }

    public static string Corpo(int codigoUf, DateTimeOffset dhEmi, string cnpj, int serie, long numero, string cnf)
    {
        var emitente = CnpjFiscal.Normalizar(cnpj);
        if (codigoUf is < 11 or > 53)
            throw new NFe55Exception("Código da UF do emitente inválido.");
        if (!Aceito(cnf, numero))
            throw new NFe55Exception("cNF inválido para a chave de acesso.");
        SerieNFe55.Validar(serie);
        if (numero < 1 || numero > SequenciaNFe55.NumeroMaximo)
            throw new NFe55Exception("Número da NF-e 55 inválido.");

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{codigoUf:00}{dhEmi:yyMM}{emitente}55{serie:000}{numero:000000000}1{cnf}");
    }

    public static int CalcularDv(string corpo)
    {
        if (corpo is not { Length: 43 })
            throw new NFe55Exception("O cálculo do DV exige os 43 caracteres anteriores da chave.");

        var peso = 2;
        var soma = 0;
        for (var i = corpo.Length - 1; i >= 0; i--)
        {
            soma += Valor(corpo[i]) * peso;
            peso = peso == 9 ? 2 : peso + 1;
        }

        var resto = soma % 11;
        return resto is 0 or 1 ? 0 : 11 - resto;
    }

    public static string TextoDhEmi(DateTimeOffset dhEmi) =>
        dhEmi.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);

    private static int Valor(char caractere)
    {
        if (caractere is >= '0' and <= '9' or >= 'A' and <= 'Z')
            return caractere - 48;

        throw new NFe55Exception("A chave contém um caractere que não entra no cálculo do DV.");
    }
}
