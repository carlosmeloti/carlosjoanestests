using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Unimake.Business.DFe.Servicos;
using Unimake.Business.DFe.Xml.NFe;
using AutorizacaoNFe = Unimake.Business.DFe.Servicos.NFe.Autorizacao;
using ConsultaProtocoloNFe = Unimake.Business.DFe.Servicos.NFe.ConsultaProtocolo;
using RetAutorizacaoNFe = Unimake.Business.DFe.Servicos.NFe.RetAutorizacao;

namespace AcaiPos.NFe55;

public sealed class CanalSefazUnimakeNFe55 : ICanalSefazNFe55
{
    public RetornoSefazNFe55 Autorizar(string xmlAssinado, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
    {
        if (string.IsNullOrWhiteSpace(xmlAssinado))
            throw new NFe55Exception("A transmissão exige o XML assinado já gravado.");

        var configuracao = CriarConfiguracao(certificado, codigoUf, ambiente);
        var nota = new NFe().LoadFromXML(xmlAssinado) ?? throw new NFe55Exception("Não foi possível ler o XML assinado.");
        var lote = new EnviNFe
        {
            Versao = "4.00",
            IdLote = "1",
            IndSinc = SimNao.Sim,
            NFe = [nota]
        };

        return Executar(() =>
        {
            using var autorizacao = new AutorizacaoNFe(lote, configuracao);
            autorizacao.Executar();
            var resultado = autorizacao.Result ?? throw new NFe55Exception("A SEFAZ não devolveu o retorno da autorização.");
            var protocolo = resultado.ProtNFe?.InfProt;
            return new RetornoSefazNFe55(
                resultado.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                resultado.XMotivo ?? string.Empty,
                protocolo?.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                protocolo?.XMotivo,
                protocolo?.NProt,
                resultado.InfRec?.NRec,
                LerTMed(resultado.InfRec?.TMed),
                autorizacao.RetornoWSString,
                XmlProc(autorizacao.NfeProcResult));
        });
    }

    public RetornoSefazNFe55 ConsultarRecibo(string nRec, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
    {
        DecisaoRetornoSefazNFe55.ExigirRecibo(nRec);
        var configuracao = CriarConfiguracao(certificado, codigoUf, ambiente);
        var pedido = new ConsReciNFe
        {
            Versao = "4.00",
            TpAmb = configuracao.TipoAmbiente,
            NRec = nRec
        };

        return Executar(() =>
        {
            using var consulta = new RetAutorizacaoNFe(pedido, configuracao);
            consulta.Executar();
            var resultado = consulta.Result ?? throw new NFe55Exception("A SEFAZ não devolveu o retorno do recibo.");
            var protocolos = resultado.ProtNFe;
            if (resultado.CStat == 104 && protocolos is not { Count: 1 })
                throw new NFe55Exception("O retorno do recibo não trouxe um único protocolo.");

            var protocolo = protocolos is { Count: 1 } ? protocolos[0].InfProt : null;
            return new RetornoSefazNFe55(
                resultado.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                resultado.XMotivo ?? string.Empty,
                protocolo?.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                protocolo?.XMotivo,
                protocolo?.NProt,
                resultado.NRec,
                null,
                consulta.RetornoWSString,
                null);
        });
    }

    public RetornoSefazNFe55 ConsultarChave(string chave, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
    {
        if (chave is not { Length: 44 })
            throw new NFe55Exception("A consulta exige a chave de acesso de 44 caracteres.");

        var configuracao = CriarConfiguracao(certificado, codigoUf, ambiente);
        return Executar(() =>
        {
            using var consulta = new ConsultaProtocoloNFe(chave, configuracao.TipoAmbiente, configuracao);
            consulta.Executar();
            var resultado = consulta.Result ?? throw new NFe55Exception("A SEFAZ não devolveu o retorno da chave.");
            var protocolo = resultado.ProtNFe?.InfProt;
            return new RetornoSefazNFe55(
                resultado.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                resultado.XMotivo ?? string.Empty,
                protocolo?.CStat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                protocolo?.XMotivo,
                protocolo?.NProt,
                null,
                null,
                consulta.RetornoWSString,
                null);
        });
    }

    private static Configuracao CriarConfiguracao(X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
    {
        if (certificado is null)
            throw new NFe55Exception("A transmissão exige o certificado aberto em memória.");
        if (codigoUf is < 11 or > 53)
            throw new NFe55Exception("A UF da chave de acesso é inválida.");

        return new Configuracao
        {
            TipoDFe = TipoDFe.NFe,
            TipoEmissao = TipoEmissao.Normal,
            TipoAmbiente = ambiente == AmbienteNFe55.Homologacao ? TipoAmbiente.Homologacao : TipoAmbiente.Producao,
            CodigoUF = codigoUf,
            CertificadoDigital = certificado,
            TimeOutWebServiceConnect = 20000
        };
    }

    private static int? LerTMed(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        return int.TryParse(texto, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var segundos)
            ? segundos
            : null;
    }

    private static string? XmlProc(NfeProc? proc)
    {
        if (proc is null)
            return null;
        var documento = proc.GerarXML();
        return documento?.OuterXml;
    }

    private static RetornoSefazNFe55 Executar(Func<RetornoSefazNFe55> acao)
    {
        try
        {
            return acao();
        }
        catch (Exception ex) when (EhComunicacao(ex))
        {
            throw new FalhaComunicacaoSefazNFe55("Sem comunicação com a SEFAZ.", ex);
        }
    }

    private static bool EhComunicacao(Exception ex)
    {
        for (Exception? atual = ex; atual is not null; atual = atual.InnerException)
        {
            if (atual is NFe55Exception or FalhaComunicacaoSefazNFe55)
                return false;
            if (atual is TimeoutException or HttpRequestException or System.Net.WebException or SocketException or IOException or TaskCanceledException)
                return true;

            var nome = atual.GetType().Name;
            if (nome.Contains("Comunicacao", StringComparison.OrdinalIgnoreCase)
                || nome.Contains("Timeout", StringComparison.OrdinalIgnoreCase)
                || nome.Contains("Connection", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
