using AcaiPos.Domain.Common;
using AcaiPos.Domain.Fiscal;

namespace AcaiPos.Domain.Tests;

public class LeitorNFeTests
{
    [Fact]
    public void Le_Chave_Numero_Total_E_Ean()
    {
        var nota = LeitorNFe.Ler(Xml("7891000315507", "100.00", "18.00"));

        Assert.Equal("35260612345678000195550010000001231234567890", nota.Chave);
        Assert.Equal("123", nota.Numero);
        Assert.Equal("1", nota.Serie);
        Assert.Equal(100.00m, nota.Total);
        Assert.Equal("12345678000195", nota.Emitente.Documento);
        Assert.Equal("Fornecedor de Açaí", nota.Emitente.Nome);
        Assert.Equal("Açaí Fornecedor", nota.Emitente.Fantasia);
        Assert.Equal("123456789", nota.Emitente.InscricaoEstadual);
        Assert.Equal("Rua do Porto", nota.Emitente.Logradouro);
        Assert.Equal("Sala 2", nota.Emitente.Complemento);
        Assert.Equal("3548500", nota.Emitente.CodigoMunicipio);
        Assert.Equal("1058", nota.Emitente.CodigoPais);
        Assert.Equal("BRASIL", nota.Emitente.Pais);
        Assert.Equal("1333333333", nota.Emitente.Telefone);
        Assert.Equal("4711301", nota.Emitente.Cnae);
        Assert.Equal("3", nota.Emitente.Crt);
        Assert.Equal("11444777000161", nota.Destinatario.Documento);
        var item = Assert.Single(nota.Itens);
        Assert.Equal("FORN-1", item.Codigo);
        Assert.Equal("7891000315507", item.CodigoBarras);
        Assert.Equal(4m, item.Quantidade);
        Assert.Equal(12.50m, item.ValorUnitario);
        Assert.Equal("20079990", item.Ncm);
        Assert.Equal("00", item.Icms.Cst);
        Assert.Equal(18m, item.Icms.Aliquota);
    }

    [Fact]
    public void Ignora_Sem_Gtin_E_Nao_Usa_O_Codigo_Aleatorio_Nem_O_Pagamento()
    {
        var nota = LeitorNFe.Ler(Xml("SEM GTIN", "80.00", "999.99"));

        Assert.Equal("123", nota.Numero);
        Assert.NotEqual("99999999", nota.Numero);
        Assert.Equal(80.00m, nota.Total);
        Assert.Null(Assert.Single(nota.Itens).CodigoBarras);
    }

    [Fact]
    public void Recusa_Modelo_Que_Nao_Seja_55()
    {
        var xml = Xml("7891000315507", "10.00", "10.00").Replace("<mod>55</mod>", "<mod>65</mod>", StringComparison.Ordinal);

        var erro = Assert.Throws<DomainException>(() => LeitorNFe.Ler(xml));

        Assert.Contains("modelo 55", erro.Message, StringComparison.Ordinal);
    }

    private static string Xml(string ean, string total, string pagamento)
        => $"""
            <nfeProc>
              <NFe>
                <infNFe Id="NFe35260612345678000195550010000001231234567890">
                  <ide>
                    <mod>55</mod>
                    <serie>1</serie>
                    <nNF>123</nNF>
                    <cNF>99999999</cNF>
                    <dhEmi>2026-06-15T10:30:00-03:00</dhEmi>
                  </ide>
                  <emit>
                    <CNPJ>12345678000195</CNPJ>
                    <xNome>Fornecedor de Açaí</xNome>
                    <xFant>Açaí Fornecedor</xFant>
                    <IE>123456789</IE>
                    <CNAE>4711301</CNAE>
                    <CRT>3</CRT>
                    <enderEmit>
                      <xLgr>Rua do Porto</xLgr>
                      <nro>10</nro>
                      <xCpl>Sala 2</xCpl>
                      <xBairro>Centro</xBairro>
                      <cMun>3548500</cMun>
                      <xMun>Santos</xMun>
                      <UF>SP</UF>
                      <CEP>11000000</CEP>
                      <cPais>1058</cPais>
                      <xPais>BRASIL</xPais>
                      <fone>1333333333</fone>
                    </enderEmit>
                  </emit>
                  <dest>
                    <CNPJ>11444777000161</CNPJ>
                    <xNome>Loja Centro</xNome>
                  </dest>
                  <det nItem="1">
                    <prod>
                      <cProd>FORN-1</cProd>
                      <cEAN>{ean}</cEAN>
                      <xProd>Açaí na tigela</xProd>
                      <NCM>20079990</NCM>
                      <CEST>1700100</CEST>
                      <uCom>UN</uCom>
                      <qCom>4.0000</qCom>
                      <vUnCom>12.50</vUnCom>
                      <vProd>50.00</vProd>
                    </prod>
                    <imposto>
                      <ICMS><ICMS00><orig>0</orig><CST>00</CST><vBC>50.00</vBC><pICMS>18.00</pICMS><vICMS>9.00</vICMS></ICMS00></ICMS>
                      <IPI><IPITrib><CST>50</CST><vBC>50.00</vBC><pIPI>0.00</pIPI><vIPI>0.00</vIPI></IPITrib></IPI>
                      <PIS><PISAliq><CST>01</CST><vBC>50.00</vBC><pPIS>1.65</pPIS><vPIS>0.82</vPIS></PISAliq></PIS>
                      <COFINS><COFINSAliq><CST>01</CST><vBC>50.00</vBC><pCOFINS>7.60</pCOFINS><vCOFINS>3.80</vCOFINS></COFINSAliq></COFINS>
                    </imposto>
                  </det>
                  <total><ICMSTot><vNF>{total}</vNF></ICMSTot></total>
                  <pag><detPag><vPag>{pagamento}</vPag></detPag></pag>
                </infNFe>
              </NFe>
            </nfeProc>
            """;
}
