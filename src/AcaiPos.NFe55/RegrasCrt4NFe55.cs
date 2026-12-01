namespace AcaiPos.NFe55;

public static class RegrasCrt4NFe55
{
    private static readonly string[] CsosnMei = ["102", "300", "400", "900"];
    private static readonly string[] CfopVenda102 = ["5102", "6102"];
    private static readonly string[] Cfop900 =
    [
        "1202", "1904", "2202", "2904", "5202", "5904", "6202", "6904",
        "1501", "1503", "1504", "1505", "1506", "1553",
        "2501", "2503", "2504", "2505", "2506", "2553",
        "5501", "5502", "5504", "5505", "5551", "5933",
        "6501", "6502", "6504", "6505", "6551", "6933"
    ];
    private static readonly string[] CfopExterior =
    [
        "1501", "1503", "1504", "1505", "1506", "1553",
        "2501", "2503", "2504", "2505", "2506", "2553",
        "5501", "5502", "5504", "5505", "5551", "5933",
        "6501", "6502", "6504", "6505", "6551", "6933"
    ];

    public static void Validar(int crt, int destino, string csosn, string cfop, IndicadorIeNFe55 indicador)
    {
        if (crt != 4)
            return;

        if (!CsosnMei.Contains(csosn))
            throw new NFe55Exception("CSOSN inválido para emitente MEI. Use 102, 300, 400 ou 900.");

        if (destino == 3)
        {
            if (!CfopExterior.Contains(cfop))
                throw new NFe55Exception("CFOP inválido para emitente MEI em operação com o exterior.");
            return;
        }

        if (csosn == "102" && !CfopVenda102.Contains(cfop))
            throw new NFe55Exception("CFOP inválido para emitente MEI com CSOSN 102.");
        if (csosn == "900" && !Cfop900.Contains(cfop))
            throw new NFe55Exception("CFOP inválido para emitente MEI com CSOSN 900.");
        if (csosn is "300" or "400" && !CfopVenda102.Contains(cfop))
            throw new NFe55Exception("CFOP inválido para emitente MEI com CSOSN 300 ou 400.");
        if (indicador == IndicadorIeNFe55.NaoContribuinte && csosn == "900" && cfop is not ("5904" or "6904"))
            throw new NFe55Exception("CSOSN 900 é incompatível com não contribuinte para este CFOP do MEI.");
    }
}
