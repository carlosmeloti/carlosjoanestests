namespace AcaiPos.NFe55;

public sealed class FalhaComunicacaoSefazNFe55 : Exception
{
    public FalhaComunicacaoSefazNFe55(string mensagem, Exception causa)
        : base(mensagem, causa)
    {
    }
}
