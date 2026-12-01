namespace AcaiPos.NFe55;

public sealed class CertificadoNFe55
{
    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string Cnpj { get; private set; } = string.Empty;
    public byte[] PfxCifrado { get; private set; } = [];
    public byte[] SenhaCifrada { get; private set; } = [];
    public DateTime NotBeforeUtc { get; private set; }
    public DateTime NotAfterUtc { get; private set; }
    public bool Ativo { get; private set; }

    private CertificadoNFe55()
    {
    }

    public static CertificadoNFe55 Instalar(
        Guid empresaId,
        string cnpj,
        byte[] pfxCifrado,
        byte[] senhaCifrada,
        DateTime notBeforeUtc,
        DateTime notAfterUtc)
    {
        if (empresaId == Guid.Empty)
            throw new NFe55Exception("O certificado exige empresa.");
        if (pfxCifrado is not { Length: > 0 } || senhaCifrada is not { Length: > 0 })
            throw new NFe55Exception("O certificado cifrado é obrigatório.");

        return new CertificadoNFe55
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            Cnpj = CnpjFiscal.Normalizar(cnpj),
            PfxCifrado = pfxCifrado,
            SenhaCifrada = senhaCifrada,
            NotBeforeUtc = notBeforeUtc,
            NotAfterUtc = notAfterUtc,
            Ativo = true
        };
    }
}
