using System.Xml;
using AcaiPos.NFe55;

namespace AcaiPos.Domain.Tests;

public class MontadorXmlNFe55Tests
{
    private static readonly DateTimeOffset Emissao = new(2026, 11, 30, 9, 21, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Xml_preserva_ordem_totais_e_exclui_nfc_e()
    {
        var comando = Comando(AmbienteNFe55.Producao, FormaIcmsNFe55.Sn102, "102", crt: 1, itens: 2);
        var emissao = NovaEmissao();
        var xml = MontadorXmlNFe55.Montar(comando, emissao, "12345678");
        var documento = new XmlDocument();
        documento.LoadXml(xml);
        var inf = documento.GetElementsByTagName("infNFe")[0]!;
        var nomes = inf.ChildNodes.Cast<XmlNode>().Select(no => no.LocalName).ToList();

        Assert.Equal("http://www.portalfiscal.inf.br/nfe", inf.NamespaceURI);
        Assert.Equal(["ide", "emit", "dest", "det", "det", "total", "transp", "pag"], nomes);
        Assert.Equal("55", Valor(documento, "mod"));
        Assert.Equal("2026-11-30T09:21:00-03:00", Valor(documento, "dhEmi"));
        Assert.Equal("2.02", Total(documento, "vProd"));
        Assert.Equal("2.02", Total(documento, "vNF"));
        Assert.Contains("ICMSSN102", xml, StringComparison.Ordinal);
        Assert.Equal("SEM GTIN", Valor(documento, "cEAN"));
        Assert.Equal("SEM GTIN", Valor(documento, "cEANTrib"));
        Assert.DoesNotContain("infNFeSupl", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("qrCode", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<mod>65</mod>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Regime_normal_escreve_cst_e_soma_itens_ja_arredondados()
    {
        var comando = Comando(AmbienteNFe55.Producao, FormaIcmsNFe55.Cst00, "00", crt: 3, itens: 5);
        var xml = MontadorXmlNFe55.Montar(comando, NovaEmissao(), "12345678");

        Assert.Contains("ICMS00", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("ICMSSN102", xml, StringComparison.Ordinal);
        Assert.Equal("5.05", Valor(Carregar(xml), "vNF"));
        Assert.Equal(5, Carregar(xml).GetElementsByTagName("det").Count);
    }

    [Fact]
    public void Grupo_de_reforma_fora_de_vigencia_nao_gera_tag()
    {
        var comando = Comando(AmbienteNFe55.Producao, FormaIcmsNFe55.Cst40, "40", crt: 3, itens: 1, reforma: true);
        var xml = MontadorXmlNFe55.Montar(comando, NovaEmissao(), "12345678", ContextoMontagemNFe55.Efetivo());

        Assert.DoesNotContain("IBSCBS", xml, StringComparison.Ordinal);
        Assert.Empty(Carregar(xml).GetElementsByTagName("IBSCBSTot"));
        Assert.Equal("1.01", Total(Carregar(xml), "vProd"));
    }

    [Fact]
    public void Grupo_de_reforma_em_vigencia_incompleto_falha()
    {
        var comando = Comando(AmbienteNFe55.Producao, FormaIcmsNFe55.Cst40, "40", crt: 3, itens: 1, reforma: true, reformaCompleta: false);
        var erro = Assert.Throws<NFe55Exception>(() =>
            MontadorXmlNFe55.Montar(comando, NovaEmissao(), "12345678", ContextoMontagemNFe55.Efetivo(new PoliticaVigenciaReforma(true, false))));

        Assert.Contains("IBS/CBS", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Grupo_de_reforma_em_vigencia_completo_entra_no_xml_sem_alterar_vprod()
    {
        var comando = Comando(AmbienteNFe55.Producao, FormaIcmsNFe55.Cst40, "40", crt: 3, itens: 1, reforma: true, reformaCompleta: true);
        var xml = MontadorXmlNFe55.Montar(comando, NovaEmissao(), "12345678", ContextoMontagemNFe55.Efetivo(new PoliticaVigenciaReforma(true, false)));

        Assert.Contains("IBSCBS", xml, StringComparison.Ordinal);
        Assert.Equal("1.01", Total(Carregar(xml), "vProd"));
        var totais = (XmlElement)Carregar(xml).GetElementsByTagName("IBSCBSTot")[0]!;
        Assert.Equal("1.00", Texto(totais, "vBCIBSCBS"));
        Assert.Equal("0.00", Texto(totais, "vIBSUF"));
        Assert.Equal("0.00", Texto(totais, "vIBSMun"));
        Assert.Equal("0.00", Texto(totais, "vIBS"));
        Assert.Equal("0.01", Texto(totais, "vCBS"));
        Assert.Equal("0.00", Texto(totais, "vDif"));
    }

    [Fact]
    public void Total_soma_os_campos_dos_itens_que_declaram_ibs_cbs()
    {
        var comando = Nota(
            Item("1", 10m, Reforma(10m, 1.00m, 0.50m, 1.50m, 2.00m)),
            Item("2", 1m, Reforma(0.30m, 0m, 0m, 0m, 0.09m)));
        var totais = Totais(XmlVigente(comando));

        Assert.Equal(2, Carregar(XmlVigente(comando)).GetElementsByTagName("IBSCBS").Count);
        Assert.Equal("10.30", Texto(totais, "vBCIBSCBS"));
        Assert.Equal("1.00", Texto(totais, "vIBSUF"));
        Assert.Equal("0.50", Texto(totais, "vIBSMun"));
        Assert.Equal("1.50", Texto(totais, "vIBS"));
        Assert.Equal("2.09", Texto(totais, "vCBS"));
    }

    [Fact]
    public void Total_permanece_quando_os_valores_de_ibs_cbs_sao_zero()
    {
        var xml = XmlVigente(Nota(Item("1", 0.30m, Reforma(0m, 0m, 0m, 0m, 0m))));
        var documento = Carregar(xml);
        var totais = Totais(xml);

        Assert.Single(documento.GetElementsByTagName("IBSCBS"));
        Assert.Equal("0.00", Texto(totais, "vBCIBSCBS"));
        Assert.Equal("0.00", Texto(totais, "vIBSUF"));
        Assert.Equal("0.00", Texto(totais, "vIBSMun"));
        Assert.Equal("0.00", Texto(totais, "vIBS"));
        Assert.Equal("0.00", Texto(totais, "vCBS"));
    }

    [Fact]
    public void Total_nao_sai_quando_nenhum_item_declara_ibs_cbs()
    {
        var xml = XmlVigente(Nota(Item("1", 10m, null), Item("2", 1m, null)));
        var documento = Carregar(xml);

        Assert.Empty(documento.GetElementsByTagName("IBSCBS"));
        Assert.Empty(documento.GetElementsByTagName("IBSCBSTot"));
    }

    [Fact]
    public void Total_soma_somente_o_item_que_declara_ibs_cbs()
    {
        var xml = XmlVigente(Nota(
            Item("1", 10m, null),
            Item("2", 0.30m, Reforma(0.30m, 0m, 0m, 0m, 0m))));
        var documento = Carregar(xml);
        var totais = Totais(xml);

        Assert.Single(documento.GetElementsByTagName("IBSCBS"));
        Assert.Equal("0.30", Texto(totais, "vBCIBSCBS"));
        Assert.Equal("0.00", Texto(totais, "vIBSUF"));
        Assert.Equal("0.00", Texto(totais, "vIBS"));
        Assert.Equal("0.00", Texto(totais, "vCBS"));
    }

    [Fact]
    public void Totalizadores_acompanham_os_campos_informados_no_item()
    {
        var informado = Reforma(1m, 0.10m, 0.05m, 0.15m, 0.20m) with
        {
            ValorDiferimentoIbsUf = 0.02m,
            ValorDevolucaoIbsUf = 0.03m,
            ValorDiferimentoIbsMunicipio = 0.04m,
            ValorDevolucaoIbsMunicipio = 0.05m,
            ValorDiferimentoCbs = 0.06m,
            ValorDevolucaoCbs = 0.07m,
            ValorCreditoPresumidoIbs = 0.08m,
            ValorCreditoPresumidoSuspensoIbs = 0.09m,
            ValorCreditoPresumidoCbs = 0.10m,
            ValorCreditoPresumidoSuspensoCbs = 0.11m
        };
        var xml = XmlVigente(Nota(Item("1", 1m, informado), Item("2", 1m, Reforma(0.30m, 0.01m, 0m, 0.01m, 0.02m))));
        var total = Totais(xml);
        var ibs = Grupo(total, "gIBS");
        var uf = Grupo(ibs, "gIBSUF");
        var municipio = Grupo(ibs, "gIBSMun");
        var cbs = Grupo(total, "gCBS");

        Assert.Equal("0.02", Texto(uf, "vDif"));
        Assert.Equal("0.03", Texto(uf, "vDevTrib"));
        Assert.Equal("0.11", Texto(uf, "vIBSUF"));
        Assert.Equal("0.04", Texto(municipio, "vDif"));
        Assert.Equal("0.05", Texto(municipio, "vDevTrib"));
        Assert.Equal("0.05", Texto(municipio, "vIBSMun"));
        Assert.Equal("0.08", Texto(ibs, "vCredPres"));
        Assert.Equal("0.09", Texto(ibs, "vCredPresCondSus"));
        Assert.Equal("0.06", Texto(cbs, "vDif"));
        Assert.Equal("0.07", Texto(cbs, "vDevTrib"));
        Assert.Equal("0.22", Texto(cbs, "vCBS"));
        Assert.Equal("0.10", Texto(cbs, "vCredPres"));
        Assert.Equal("0.11", Texto(cbs, "vCredPresCondSus"));
    }

    [Fact]
    public void Gtin_interno_de_prefixo_20_sai_como_sem_gtin()
    {
        var cadastro = Cadastro(3, "102", "5102");
        var item = cadastro.Itens[0] with { CodigoBarras = "2000000000022", IcmsCst = "00", AliquotaIcms = 19m };
        var comando = TradutorComandoNFe55.Traduzir(cadastro with { Crt = 3, Itens = [item] });
        var xml = MontadorXmlNFe55.Montar(comando, NovaEmissao(), "12345678");
        var documento = Carregar(xml);
        var produto = documento.GetElementsByTagName("prod")[0]!;
        var nomes = produto.ChildNodes.Cast<XmlNode>().Select(no => no.LocalName).ToList();

        Assert.Equal(GtinNFe55.SemGtin, comando.Itens[0].Gtin);
        Assert.Equal("SEM GTIN", Valor(documento, "cEAN"));
        Assert.Equal("SEM GTIN", Valor(documento, "cEANTrib"));
        Assert.DoesNotContain("2000000000022", xml, StringComparison.Ordinal);
        Assert.True(nomes.IndexOf("cProd") + 1 == nomes.IndexOf("cEAN"));
        Assert.True(nomes.IndexOf("cEANTrib") + 1 == nomes.IndexOf("uTrib"));
    }

    [Fact]
    public void Tradutor_mei_rejeita_csosn_e_cfop_incompativeis()
    {
        Assert.Throws<NFe55Exception>(() => TradutorComandoNFe55.Traduzir(Cadastro(4, "103", "5102")));
        Assert.Throws<NFe55Exception>(() => TradutorComandoNFe55.Traduzir(Cadastro(4, "102", "5101")));
        Assert.Throws<NFe55Exception>(() => TradutorComandoNFe55.Traduzir(Cadastro(4, "900", "5102", IndicadorIeNFe55.NaoContribuinte)));

        var aceito = TradutorComandoNFe55.Traduzir(Cadastro(4, "102", "5102"));
        Assert.Equal(FormaIcmsNFe55.Sn102, aceito.Itens[0].Icms.Forma);
    }

    [Fact]
    public void Tradutor_recusa_item_sem_ncm()
    {
        var erro = Assert.Throws<NFe55Exception>(() => TradutorComandoNFe55.Traduzir(Cadastro(1, "102", "5102", ncm: "")));
        Assert.Contains("NCM", erro.Message, StringComparison.Ordinal);
    }

    private static XmlDocument Carregar(string xml)
    {
        var documento = new XmlDocument();
        documento.LoadXml(xml);
        return documento;
    }

    private static string Valor(XmlDocument documento, string nome) =>
        documento.GetElementsByTagName(nome)[0]!.InnerText;

    private static string Texto(XmlElement elemento, string nome) =>
        elemento.GetElementsByTagName(nome)[0]!.InnerText;

    private static XmlElement Grupo(XmlElement elemento, string nome) =>
        (XmlElement)elemento.GetElementsByTagName(nome)[0]!;

    private static string Total(XmlDocument documento, string nome) =>
        ((XmlElement)documento.GetElementsByTagName("ICMSTot")[0]!).GetElementsByTagName(nome)[0]!.InnerText;

    private static EmissaoNFe55 NovaEmissao()
    {
        var emissao = EmissaoNFe55.Criar(Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);
        emissao.AtribuirNumero(1);
        return emissao;
    }

    private static ComandoNFe55 Comando(
        AmbienteNFe55 ambiente,
        FormaIcmsNFe55 forma,
        string codigo,
        int crt,
        int itens,
        bool reforma = false,
        bool reformaCompleta = false)
    {
        var lista = Enumerable.Range(1, itens).Select(indice =>
        {
            var icms = forma == FormaIcmsNFe55.Cst00
                ? new GrupoIcmsNFe55(forma, 0, codigo, 1.01m, 18m, 0.18m)
                : new GrupoIcmsNFe55(forma, 0, codigo, null, null, null);
            ReformaItemNFe55? bloco = reforma
                ? reformaCompleta
                    ? new ReformaItemNFe55("000", "000001", 1m, 0.1m, 0m, 0m, 0m, 0m, 0.9m, 0.01m, null, null)
                    : new ReformaItemNFe55("000", null, null, null, null, null, null, null, null, null, null, null)
                : null;
            return new ItemComandoNFe55(
                indice.ToString(),
                "Item " + indice,
                "19059090",
                "5102",
                "UN",
                1m,
                1.005m,
                0m,
                icms,
                new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
                new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
                bloco);
        }).ToList();
        var total = lista.Sum(ComandoNFe55.ValorProduto);
        return new ComandoNFe55(
            Emissao,
            "VENDA",
            1,
            1,
            1,
            1,
            ambiente,
            Emitente(crt),
            Destinatario(),
            lista,
            [new PagamentoComandoNFe55("01", total)]);
    }

    private static CadastroEmissaoNFe55 Cadastro(
        int crt,
        string csosn,
        string cfop,
        IndicadorIeNFe55 indicador = IndicadorIeNFe55.Contribuinte,
        string ncm = "19059090") =>
        new(
            crt,
            0m,
            0m,
            AmbienteNFe55.Producao,
            Emissao,
            "VENDA",
            1,
            "01",
            Emitente(crt),
            Destinatario(indicador),
            [new CadastroItemNFe55("1", "Bolo", ncm, cfop, "UN", 1m, 10m, 0, csosn, "40", 0m, "49", "49")]);

    private static string XmlVigente(ComandoNFe55 comando) =>
        MontadorXmlNFe55.Montar(
            comando,
            NovaEmissao(),
            "12345678",
            ContextoMontagemNFe55.Efetivo(new PoliticaVigenciaReforma(true, false)));

    private static XmlElement Totais(string xml) =>
        (XmlElement)Carregar(xml).GetElementsByTagName("IBSCBSTot")[0]!;

    private static ComandoNFe55 Nota(params ItemComandoNFe55[] itens)
    {
        var total = itens.Sum(ComandoNFe55.ValorProduto);
        return new ComandoNFe55(
            Emissao, "VENDA", 1, 1, 1, 1, AmbienteNFe55.Producao,
            Emitente(3), Destinatario(), itens, [new PagamentoComandoNFe55("01", total)]);
    }

    private static ItemComandoNFe55 Item(string codigo, decimal unitario, ReformaItemNFe55? reforma) =>
        new(
            codigo, "Item", "19059090", "5102", "UN", 1m, unitario, 0m,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Cst40, 0, "40", null, null, null),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            reforma);

    private static ReformaItemNFe55 Reforma(decimal baseCalculo, decimal uf, decimal municipio, decimal ibs, decimal cbs) =>
        new("000", "000001", baseCalculo, 0.1m, uf, 0m, municipio, ibs, 0.9m, cbs, null, null);

    private static EmitenteComandoNFe55 Emitente(int crt) =>
        new("11222333000181", "Açaí Central", "Açaí", "123456789", crt, Endereco("SP", 35, "3550308"));

    private static DestinatarioComandoNFe55 Destinatario(IndicadorIeNFe55 indicador = IndicadorIeNFe55.NaoContribuinte) =>
        new("12345678901", "Cliente", indicador, null, Endereco("SP", 35, "3550308"));

    private static EnderecoNFe55 Endereco(string uf, int codigoUf, string municipio) =>
        new("Rua A", "10", "Centro", "Sao Paulo", uf, codigoUf, municipio, "01001000");
}
