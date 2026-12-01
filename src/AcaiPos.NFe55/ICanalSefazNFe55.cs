using System.Security.Cryptography.X509Certificates;

namespace AcaiPos.NFe55;

public interface ICanalSefazNFe55
{
    RetornoSefazNFe55 Autorizar(string xmlAssinado, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente);

    RetornoSefazNFe55 ConsultarRecibo(string nRec, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente);

    RetornoSefazNFe55 ConsultarChave(string chave, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente);
}
