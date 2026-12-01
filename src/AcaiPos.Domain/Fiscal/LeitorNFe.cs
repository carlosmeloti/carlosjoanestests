using System.Globalization;
using System.Xml.Linq;
using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Fiscal;

public static class LeitorNFe
{
    public static NotaFiscalCompra Ler(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new DomainException("XML da nota é obrigatório.");

        XDocument documento;
        try
        {
            documento = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException)
        {
            throw new DomainException("XML da nota não pôde ser lido.");
        }

        var inf = documento.Descendants().FirstOrDefault(elemento => elemento.Name.LocalName == "infNFe")
            ?? throw new DomainException("A nota não tem o bloco infNFe.");
        var ide = Filho(inf, "ide") ?? throw new DomainException("A nota não tem o bloco ide.");
        if (Texto(ide, "mod") != "55")
            throw new DomainException("Somente a NFe modelo 55 entra por aqui.");

        var chave = new string(((string?)inf.Attribute("Id") ?? string.Empty).Where(char.IsDigit).ToArray());
        if (chave.Length != 44)
            throw new DomainException("A chave da nota deve ter 44 dígitos.");

        var numero = Texto(ide, "nNF");
        if (numero.Length == 0)
            throw new DomainException("A nota não tem número.");
        var serie = Texto(ide, "serie");
        var emissao = Data(ide, "dhEmi");
        var totais = Filho(inf, "total") ?? throw new DomainException("A nota não tem o bloco total.");
        var icmsTot = Filho(totais, "ICMSTot") ?? throw new DomainException("A nota não tem o total do ICMS.");
        var total = DecimalObrigatorio(icmsTot, "vNF", "Total da nota");

        var emitente = Participante(Filho(inf, "emit") ?? throw new DomainException("A nota não tem emitente."), exigeDocumento: true);
        var destinatario = Participante(Filho(inf, "dest") ?? throw new DomainException("A nota não tem destinatário."), exigeDocumento: true);
        var itens = inf.Elements().Where(elemento => elemento.Name.LocalName == "det").Select(Item).ToList();
        if (itens.Count == 0)
            throw new DomainException("A nota não tem itens.");

        return new NotaFiscalCompra(chave, numero, serie, emissao, total, emitente, destinatario, itens);
    }

    private static ParticipanteNota Participante(XElement bloco, bool exigeDocumento)
    {
        var documento = Texto(bloco, "CNPJ");
        if (documento.Length == 0)
            documento = Texto(bloco, "CPF");
        if (exigeDocumento && documento.Length is not (11 or 14))
            throw new DomainException("O documento do emitente ou do destinatário deve ter 11 ou 14 dígitos.");

        var endereco = Filho(bloco, "enderEmit") ?? Filho(bloco, "enderDest");
        return new ParticipanteNota(
            documento,
            Texto(bloco, "xNome"),
            Opcional(bloco, "xFant"),
            Opcional(bloco, "IE"),
            endereco is null ? null : Opcional(endereco, "xLgr"),
            endereco is null ? null : Opcional(endereco, "nro"),
            endereco is null ? null : Opcional(endereco, "xBairro"),
            endereco is null ? null : Opcional(endereco, "xMun"),
            endereco is null ? null : Opcional(endereco, "UF"),
            endereco is null ? null : Opcional(endereco, "CEP"),
            endereco is null ? null : Opcional(endereco, "fone"),
            endereco is null ? null : Opcional(endereco, "xCpl"),
            endereco is null ? null : Opcional(endereco, "cMun"),
            endereco is null ? null : Opcional(endereco, "cPais"),
            endereco is null ? null : Opcional(endereco, "xPais"),
            Opcional(bloco, "IEST"),
            Opcional(bloco, "IM"),
            Opcional(bloco, "CNAE"),
            Opcional(bloco, "CRT"));
    }

    private static ItemNotaFiscal Item(XElement det)
    {
        var produto = Filho(det, "prod") ?? throw new DomainException("Há um item sem o bloco prod.");
        var imposto = Filho(det, "imposto");
        var numero = 0;
        _ = int.TryParse((string?)det.Attribute("nItem"), NumberStyles.Integer, CultureInfo.InvariantCulture, out numero);
        if (numero <= 0)
            throw new DomainException("Há um item sem o número nItem.");

        var codigo = Texto(produto, "cProd");
        if (codigo.Length == 0)
            throw new DomainException($"O item {numero} não tem código do fornecedor.");
        var descricao = Texto(produto, "xProd");
        if (descricao.Length < 3)
            throw new DomainException($"O item {numero} precisa de uma descrição com ao menos 3 caracteres.");

        var quantidade = DecimalObrigatorio(produto, "qCom", $"Quantidade do item {numero}");
        if (quantidade <= 0)
            throw new DomainException($"A quantidade do item {numero} deve ser maior que zero.");

        var icms = Filho(imposto, "ICMS");
        return new ItemNotaFiscal(
            numero,
            codigo,
            descricao,
            CodigoBarras(Opcional(produto, "cEAN")),
            Texto(produto, "uCom"),
            quantidade,
            DecimalObrigatorio(produto, "vUnCom", $"Custo do item {numero}"),
            DecimalObrigatorio(produto, "vProd", $"Valor do item {numero}"),
            Texto(produto, "NCM"),
            Opcional(produto, "CEST"),
            Origem(icms),
            Imposto(icms, "pICMS", "vICMS"),
            Imposto(Filho(imposto, "IPI"), "pIPI", "vIPI"),
            Imposto(Filho(imposto, "PIS"), "pPIS", "vPIS"),
            Imposto(Filho(imposto, "COFINS"), "pCOFINS", "vCOFINS"));
    }

    private static string? CodigoBarras(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        var limpo = texto.Trim();
        if (limpo.Equals("SEM GTIN", StringComparison.OrdinalIgnoreCase))
            return null;
        return limpo.All(char.IsDigit) ? limpo : null;
    }

    private static int Origem(XElement? icms)
    {
        var texto = icms is null ? null : Opcional(icms, "orig");
        return int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var origem) ? origem : 0;
    }

    private static ImpostoNota Imposto(XElement? grupo, string aliquota, string valor)
    {
        if (grupo is null)
            return new ImpostoNota(null, 0, 0, 0);
        var cst = Opcional(grupo, "CSOSN") ?? Opcional(grupo, "CST");
        return new ImpostoNota(cst, DecimalGrupo(grupo, "vBC"), DecimalGrupo(grupo, aliquota), DecimalGrupo(grupo, valor));
    }

    private static XElement? Filho(XElement? pai, string nome)
        => pai?.Elements().FirstOrDefault(elemento => elemento.Name.LocalName == nome);

    private static string Texto(XElement pai, string nome)
        => (Opcional(pai, nome) ?? string.Empty).Trim();

    private static string? Opcional(XElement pai, string nome)
    {
        var texto = pai.Descendants().FirstOrDefault(elemento => elemento.Name.LocalName == nome)?.Value;
        return string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
    }

    private static decimal DecimalObrigatorio(XElement pai, string nome, string rotulo)
    {
        var texto = Opcional(pai, nome);
        if (texto is null || !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor))
            throw new DomainException($"{rotulo} não pôde ser lido.");
        return valor;
    }

    private static decimal DecimalGrupo(XElement pai, string nome)
    {
        var texto = Opcional(pai, nome);
        return texto is not null && decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor)
            ? valor
            : 0;
    }

    private static DateTime Data(XElement pai, string nome)
    {
        var texto = Opcional(pai, nome);
        if (texto is null || !DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var data))
            throw new DomainException("A data de emissão não pôde ser lida.");
        return data.UtcDateTime;
    }
}
