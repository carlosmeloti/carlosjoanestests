namespace AcaiPos.NFe55;

public enum TipoDecisaoRetornoNFe55
{
    Autorizada,
    Rejeitada,
    Denegada,
    Aguardando,
    ChaveInexistente
}

public sealed record DecisaoRetornoSefazNFe55(
    TipoDecisaoRetornoNFe55 Tipo,
    string CStat,
    string XMotivo,
    string? NProt,
    string? NRec,
    int? TMedSegundos)
{
    public static DecisaoRetornoSefazNFe55 Decidir(RetornoSefazNFe55 retorno)
    {
        if (retorno.CStat == "104")
        {
            if (string.IsNullOrWhiteSpace(retorno.CStatProtocolo))
                throw new NFe55Exception("O lote processado não trouxe o protocolo da nota.");

            return Classificar(
                retorno.CStatProtocolo,
                retorno.XMotivoProtocolo ?? retorno.XMotivo,
                retorno.NProt,
                retorno.NRec,
                retorno.TMedSegundos);
        }

        return Classificar(retorno.CStat, retorno.XMotivo, retorno.NProt, retorno.NRec, retorno.TMedSegundos);
    }

    private static DecisaoRetornoSefazNFe55 Classificar(
        string cStat,
        string xMotivo,
        string? nProt,
        string? nRec,
        int? tMedSegundos)
    {
        var codigo = ExigirCodigo(cStat);
        var motivo = xMotivo ?? string.Empty;
        if (codigo is "100" or "150")
        {
            return new DecisaoRetornoSefazNFe55(
                TipoDecisaoRetornoNFe55.Autorizada,
                codigo,
                motivo,
                ExigirProtocolo(nProt),
                nRec,
                tMedSegundos);
        }

        if (codigo is "110" or "301" or "302" or "303")
            return new DecisaoRetornoSefazNFe55(TipoDecisaoRetornoNFe55.Denegada, codigo, motivo, nProt, nRec, tMedSegundos);

        if (codigo is "103" or "105")
        {
            if (codigo == "103")
                ExigirRecibo(nRec);
            return new DecisaoRetornoSefazNFe55(TipoDecisaoRetornoNFe55.Aguardando, codigo, motivo, null, nRec, tMedSegundos);
        }

        if (codigo == "217")
            return new DecisaoRetornoSefazNFe55(TipoDecisaoRetornoNFe55.ChaveInexistente, codigo, motivo, null, null, null);

        if (codigo == "104")
            throw new NFe55Exception("O protocolo interno não pode repetir o código do lote.");

        return new DecisaoRetornoSefazNFe55(TipoDecisaoRetornoNFe55.Rejeitada, codigo, motivo, nProt, nRec, tMedSegundos);
    }

    private static string ExigirCodigo(string cStat)
    {
        if (cStat is not { Length: 3 or 4 } || cStat.Any(c => !char.IsDigit(c)))
            throw new NFe55Exception("O cStat da SEFAZ deve ter 3 ou 4 dígitos.");
        return cStat;
    }

    public static string ExigirProtocolo(string? nProt)
    {
        if (nProt is not { Length: 15 or 17 } || nProt.Any(c => !char.IsDigit(c)))
            throw new NFe55Exception("O protocolo de autorização deve ter 15 ou 17 dígitos.");
        return nProt;
    }

    public static string ExigirRecibo(string? nRec)
    {
        if (nRec is not { Length: 15 } || nRec.Any(c => !char.IsDigit(c)))
            throw new NFe55Exception("O recibo da SEFAZ deve ter 15 dígitos.");
        return nRec;
    }
}
