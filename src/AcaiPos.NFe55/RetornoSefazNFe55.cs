namespace AcaiPos.NFe55;

public sealed record RetornoSefazNFe55(
    string CStat,
    string XMotivo,
    string? CStatProtocolo,
    string? XMotivoProtocolo,
    string? NProt,
    string? NRec,
    int? TMedSegundos,
    string? XmlRetorno,
    string? XmlProc);
