using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using Unimake.Business.DFe.Security;

namespace AcaiPos.NFe55;

public static class AssinadorXmlNFe55
{
    public static string Assinar(string xml, X509Certificate2 certificado)
    {
        if (!certificado.HasPrivateKey)
            throw new NFe55Exception("O certificado não possui chave privada.");

        var documento = new XmlDocument { PreserveWhitespace = true };
        documento.LoadXml(xml);
        AssinaturaDigital.Assinar(documento, "NFe", "infNFe", certificado, AlgorithmType.Sha1, true, "Id", false, false);
        return documento.OuterXml;
    }

    public static void Conferir(string xml)
    {
        var documento = new XmlDocument { PreserveWhitespace = true };
        documento.LoadXml(xml);
        var ns = new XmlNamespaceManager(documento.NameTable);
        ns.AddNamespace("ds", SignedXml.XmlDsigNamespaceUrl);
        var no = documento.SelectSingleNode("//ds:Signature", ns) as XmlElement
            ?? throw new NFe55Exception("O XML assinado não contém Signature.");
        var assinatura = new SignedXml(documento);
        assinatura.LoadXml(no);
        if (!assinatura.CheckSignature())
            throw new NFe55Exception("A assinatura do XML não confere.");
    }
}
