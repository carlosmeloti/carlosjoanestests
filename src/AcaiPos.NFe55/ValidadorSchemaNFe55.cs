using System.Xml;
using System.Xml.Schema;

namespace AcaiPos.NFe55;

public static class ValidadorSchemaNFe55
{
    public static void Validar(string xml, string diretorioSchema)
    {
        var caminho = Path.Combine(diretorioSchema, "nfe_v4.00.xsd");
        if (!File.Exists(caminho))
            throw new NFe55Exception("O schema da NF-e 55 não está disponível.");

        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add("http://www.portalfiscal.inf.br/nfe", caminho);
        schemas.Compile();

        var documento = new XmlDocument { PreserveWhitespace = true, Schemas = schemas };
        documento.LoadXml(xml);
        var erros = new List<string>();
        documento.Validate((_, evento) =>
        {
            if (evento.Severity == XmlSeverityType.Error)
                erros.Add(evento.Message);
        });
        if (erros.Count > 0)
            throw new NFe55Exception("O XML assinado não passou no schema da NF-e 55. " + string.Join(" ", erros.Take(3)));
    }
}
