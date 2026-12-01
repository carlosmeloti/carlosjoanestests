namespace AcaiPos.NFe55;

public sealed class TentativaEmissaoNFe55
{
    public Guid Id { get; private set; }
    public Guid EmissaoId { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string CnpjEmitente { get; private set; } = string.Empty;
    public int Serie { get; private set; }
    public long Numero { get; private set; }
    public AmbienteNFe55 Ambiente { get; private set; }
    public int Ordem { get; private set; }
    public EstadoTentativaNFe55 Situacao { get; private set; }
    public string? PosseId { get; private set; }
    public DateTime? PosseAteUtc { get; private set; }
    public DateTime CriadaEmUtc { get; private set; }
    public string? XmlAssinado { get; private set; }
    public string? HashXmlAssinado { get; private set; }
    public string? CStat { get; private set; }
    public string? XMotivo { get; private set; }
    public string? NProt { get; private set; }
    public string? NRec { get; private set; }
    public int? TMedSegundos { get; private set; }
    public string? XmlRetorno { get; private set; }
    public string? XmlProc { get; private set; }
    public DateTime? ProximaConsultaReciboUtc { get; private set; }

    public bool PossuiAssinatura => XmlAssinado is not null;

    public void GravarAssinatura(string xml, string hash)
    {
        if (PossuiAssinatura)
            throw new NFe55Exception("A tentativa já possui XML assinado.");
        if (Situacao != EstadoTentativaNFe55.NaoTransmitida)
            throw new NFe55Exception("A assinatura exige tentativa não transmitida.");
        if (string.IsNullOrWhiteSpace(xml) || !xml.Contains("<Signature", StringComparison.Ordinal))
            throw new NFe55Exception("O XML assinado é obrigatório.");
        if (hash is not { Length: 64 })
            throw new NFe55Exception("O hash do XML assinado é obrigatório.");

        XmlAssinado = xml;
        HashXmlAssinado = hash;
    }

    private TentativaEmissaoNFe55()
    {
    }

    public static TentativaEmissaoNFe55 Abrir(EmissaoNFe55 emissao, DateTime criadaEmUtc)
    {
        if (emissao.Estado != EstadoEmissaoNFe55.NumeroReservado || emissao.Numero is null)
            throw new NFe55Exception("A tentativa exige um número já reservado.");

        return new TentativaEmissaoNFe55
        {
            Id = Guid.NewGuid(),
            EmissaoId = emissao.Id,
            EmpresaId = emissao.EmpresaId,
            CnpjEmitente = emissao.CnpjEmitente,
            Serie = emissao.Serie,
            Numero = emissao.Numero.Value,
            Ambiente = emissao.Ambiente,
            Ordem = 1,
            Situacao = EstadoTentativaNFe55.NaoTransmitida,
            CriadaEmUtc = criadaEmUtc
        };
    }

    public bool FoiTransmitida => Situacao != EstadoTentativaNFe55.NaoTransmitida;

    public bool PodeTransmitir(string posseId, DateTime agoraUtc) =>
        Situacao == EstadoTentativaNFe55.EmProcessamento
        && PosseId == posseId
        && PosseAteUtc is not null
        && PosseAteUtc > agoraUtc;

    public void Assumir(string posseId, DateTime agoraUtc, TimeSpan prazo)
    {
        if (string.IsNullOrWhiteSpace(posseId))
            throw new NFe55Exception("A posse da tentativa precisa de identificação.");
        if (prazo <= TimeSpan.Zero)
            throw new NFe55Exception("O prazo da posse precisa ser positivo.");

        var livre = Situacao == EstadoTentativaNFe55.NaoTransmitida
            || (Situacao == EstadoTentativaNFe55.EmProcessamento && (PosseAteUtc is null || PosseAteUtc <= agoraUtc));
        if (!livre)
            throw new NFe55Exception("A tentativa não está livre para processamento.");

        Situacao = EstadoTentativaNFe55.EmProcessamento;
        PosseId = posseId.Trim();
        PosseAteUtc = agoraUtc.Add(prazo);
    }

    public void RegistrarAusenciaDeResposta()
    {
        if (Situacao != EstadoTentativaNFe55.EmProcessamento)
            throw new NFe55Exception("Só uma tentativa em processamento pode ficar com resultado desconhecido.");
        if (NRec is not null)
            throw new NFe55Exception("A tentativa com recibo continua pela consulta do recibo.");

        Situacao = EstadoTentativaNFe55.Desconhecida;
        PosseId = null;
        PosseAteUtc = null;
    }

    public void RegistrarAguardo(string cStat, string xMotivo, string nRec, int tMedSegundos, string? xmlRetorno, DateTime proximaConsultaUtc)
    {
        var recibo = DecisaoRetornoSefazNFe55.ExigirRecibo(nRec);
        if (cStat is not ("103" or "105"))
            throw new NFe55Exception("O aguardo exige cStat 103 ou 105.");
        if (tMedSegundos < 1)
            throw new NFe55Exception("A espera do recibo precisa ser positiva.");
        if (Situacao == EstadoTentativaNFe55.AguardandoConfirmacao && !string.Equals(NRec, recibo, StringComparison.Ordinal))
            throw new NFe55Exception("A consulta do recibo não troca o nRec já gravado.");
        if (Situacao != EstadoTentativaNFe55.EmProcessamento && Situacao != EstadoTentativaNFe55.AguardandoConfirmacao)
            throw new NFe55Exception("O aguardo exige processamento ou consulta de recibo em andamento.");

        CStat = cStat;
        XMotivo = xMotivo ?? string.Empty;
        NRec = recibo;
        TMedSegundos = tMedSegundos;
        XmlRetorno = xmlRetorno;
        ProximaConsultaReciboUtc = proximaConsultaUtc;
        Situacao = EstadoTentativaNFe55.AguardandoConfirmacao;
        PosseId = null;
        PosseAteUtc = null;
    }

    public void RegistrarAutorizacao(string cStat, string xMotivo, string nProt, string? xmlRetorno, string? xmlProc)
    {
        ExigirRetornoDefinitivo();
        if (cStat is not ("100" or "150"))
            throw new NFe55Exception("A autorização exige cStat 100 ou 150.");

        GravarDefinitivo(EstadoTentativaNFe55.Autorizada, cStat, xMotivo, DecisaoRetornoSefazNFe55.ExigirProtocolo(nProt), xmlRetorno, xmlProc);
    }

    public void RegistrarRejeicao(string cStat, string xMotivo, string? nProt, string? xmlRetorno)
    {
        ExigirRetornoDefinitivo();
        if (cStat is not { Length: 3 or 4 })
            throw new NFe55Exception("A rejeição exige o cStat da nota.");

        GravarDefinitivo(EstadoTentativaNFe55.Rejeitada, cStat, xMotivo, nProt, xmlRetorno, null);
    }

    public void RegistrarDenegacao(string cStat, string xMotivo, string? nProt, string? xmlRetorno)
    {
        ExigirRetornoDefinitivo();
        if (cStat is not ("110" or "301" or "302" or "303"))
            throw new NFe55Exception("A denegação exige cStat 110, 301, 302 ou 303.");

        GravarDefinitivo(EstadoTentativaNFe55.Denegada, cStat, xMotivo, nProt, xmlRetorno, null);
    }

    public void RegistrarChaveInexistente(string xMotivo, string? xmlRetorno)
    {
        if (Situacao != EstadoTentativaNFe55.Desconhecida || NRec is not null)
            throw new NFe55Exception("A chave inexistente só se registra numa tentativa desconhecida e sem recibo.");

        CStat = "217";
        XMotivo = xMotivo ?? string.Empty;
        XmlRetorno = xmlRetorno;
        NProt = null;
        XmlProc = null;
    }

    private void ExigirRetornoDefinitivo()
    {
        if (Situacao is not (EstadoTentativaNFe55.EmProcessamento
            or EstadoTentativaNFe55.AguardandoConfirmacao
            or EstadoTentativaNFe55.Desconhecida))
            throw new NFe55Exception("O resultado definitivo exige uma tentativa em aberto.");
    }

    private void GravarDefinitivo(EstadoTentativaNFe55 situacao, string cStat, string xMotivo, string? nProt, string? xmlRetorno, string? xmlProc)
    {
        CStat = cStat;
        XMotivo = xMotivo ?? string.Empty;
        NProt = nProt;
        XmlRetorno = xmlRetorno;
        XmlProc = xmlProc;
        Situacao = situacao;
        PosseId = null;
        PosseAteUtc = null;
        ProximaConsultaReciboUtc = null;
    }
}
