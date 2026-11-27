using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Etiquetas;

public static class CodigoBarrasEtiqueta
{
    public const int DpiCabeca = 203;
    public const int ModuloMinimoPx = 2;
    public const int ModulosEan13 = 113;

    private static readonly string[] ParidadeEan =
    [
        "LLLLLL",
        "LLGLGG",
        "LLGGLG",
        "LLGGGL",
        "LGLLGG",
        "LGGLLG",
        "LGGGLL",
        "LGLGLG",
        "LGLGGL",
        "LGGLGL"
    ];

    private static readonly string[] EsquerdaL =
    [
        "0001101", "0011001", "0010011", "0111101", "0100011",
        "0110001", "0101111", "0111011", "0110111", "0001011"
    ];

    private static readonly string[] EsquerdaG =
    [
        "0100111", "0110011", "0011011", "0100001", "0011101",
        "0111001", "0000101", "0010001", "0001001", "0010111"
    ];

    private static readonly string[] Direita =
    [
        "1110010", "1100110", "1101100", "1000010", "1011100",
        "1001110", "1010000", "1000100", "1001000", "1110100"
    ];

    private static readonly string[] Code128 =
    [
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
        "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
        "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
        "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
        "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
        "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
        "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
        "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
        "114131", "311141", "411131", "211412", "211214", "211232", "2331112"
    ];

    public static bool TabelasConsistentes()
    {
        if (Code128.Length != 107)
            return false;
        for (var i = 0; i < 106; i++)
        {
            if (Code128[i].Sum(digito => digito - '0') != 11)
                return false;
        }

        return Code128[106].Sum(digito => digito - '0') == 13;
    }

    public static bool EhEan13(string? codigo)
    {
        if (codigo is not { Length: 13 } || codigo.Any(digito => !char.IsDigit(digito)))
            return false;

        return codigo[12] == DigitoEan13(codigo[..12]);
    }

    public static bool LarguraLegivel(decimal larguraMm, int modulos)
    {
        if (modulos <= 0)
            return true;

        var pixels = larguraMm / 25.4m * DpiCabeca;
        return pixels / modulos >= ModuloMinimoPx;
    }

    public static bool[] Modulos(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("Informe o código de barras.");

        return EhEan13(codigo) ? ModulosEan(codigo) : ModulosCode128(codigo.Trim());
    }

    private static char DigitoEan13(string doze)
    {
        var soma = 0;
        for (var i = 0; i < 12; i++)
        {
            var digito = doze[i] - '0';
            soma += (i % 2 == 0) ? digito : digito * 3;
        }

        return (char)('0' + (10 - soma % 10) % 10);
    }

    private static bool[] ModulosEan(string codigo)
    {
        var modulos = new List<bool>(ModulosEan13);
        modulos.AddRange(Enumerable.Repeat(false, 11));
        AcrescentarBits(modulos, "101");
        var paridade = ParidadeEan[codigo[0] - '0'];
        for (var i = 0; i < 6; i++)
        {
            var digito = codigo[i + 1] - '0';
            AcrescentarBits(modulos, paridade[i] == 'L' ? EsquerdaL[digito] : EsquerdaG[digito]);
        }

        AcrescentarBits(modulos, "01010");
        for (var i = 7; i < 13; i++)
            AcrescentarBits(modulos, Direita[codigo[i] - '0']);
        AcrescentarBits(modulos, "101");
        modulos.AddRange(Enumerable.Repeat(false, 7));
        return modulos.ToArray();
    }

    private static bool[] ModulosCode128(string codigo)
    {
        var valores = new List<int> { 104 };
        foreach (var caractere in codigo)
        {
            var valor = caractere - 32;
            if (valor is < 0 or > 95)
                throw new DomainException("O código de barras tem um caractere que a etiqueta não imprime.");
            valores.Add(valor);
        }

        var soma = valores[0];
        for (var i = 1; i < valores.Count; i++)
            soma += valores[i] * i;
        valores.Add(soma % 103);

        var modulos = new List<bool>();
        modulos.AddRange(Enumerable.Repeat(false, 10));
        foreach (var valor in valores)
            AcrescentarLarguras(modulos, Code128[valor]);
        AcrescentarLarguras(modulos, Code128[106]);
        modulos.AddRange(Enumerable.Repeat(false, 10));
        return modulos.ToArray();
    }

    private static void AcrescentarBits(List<bool> destino, string bits)
    {
        foreach (var bit in bits)
            destino.Add(bit == '1');
    }

    private static void AcrescentarLarguras(List<bool> destino, string larguras)
    {
        var barra = true;
        foreach (var digito in larguras)
        {
            var n = digito - '0';
            for (var i = 0; i < n; i++)
                destino.Add(barra);
            barra = !barra;
        }
    }
}
