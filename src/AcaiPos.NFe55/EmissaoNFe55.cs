namespace AcaiPos.NFe55;

public sealed class EmissaoNFe55
{
    public const int Modelo = 55;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid LojaId { get; private set; }
    public string CnpjEmitente { get; private set; } = string.Empty;
    public int Serie { get; private set; }
    public long? Numero { get; private set; }
    public AmbienteNFe55 Ambiente { get; private set; }
    public EstadoEmissaoNFe55 Estado { get; private set; }
    public DateTime CriadaEmUtc { get; private set; }
    public string? Cnf { get; private set; }
    public string? Chave { get; private set; }
    public string? DhEmiTexto { get; private set; }
    public string? HashComando { get; private set; }
    public string? XmlRascunho { get; private set; }

    private EmissaoNFe55()
    {
    }

    public static EmissaoNFe55 Criar(
        Guid empresaId,
        Guid lojaId,
        string cnpjEmitente,
        int serie,
        AmbienteNFe55 ambiente,
        DateTime criadaEmUtc)
    {
        if (empresaId == Guid.Empty || lojaId == Guid.Empty)
            throw new NFe55Exception("A emissão exige empresa e estabelecimento.");

        return new EmissaoNFe55
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            LojaId = lojaId,
            CnpjEmitente = CnpjFiscal.Normalizar(cnpjEmitente),
            Serie = SerieNFe55.Validar(serie),
            Ambiente = ambiente,
            Estado = EstadoEmissaoNFe55.Rascunho,
            CriadaEmUtc = criadaEmUtc
        };
    }

    public void AtribuirNumero(long numero)
    {
        if (Estado != EstadoEmissaoNFe55.Rascunho || Numero is not null)
            throw new NFe55Exception("O número só pode ser atribuído uma vez, a partir do rascunho.");
        if (numero < 1 || numero > SequenciaNFe55.NumeroMaximo)
            throw new NFe55Exception("Número da NF-e 55 inválido.");

        Numero = numero;
        Estado = EstadoEmissaoNFe55.NumeroReservado;
    }

    public bool PossuiRascunho => XmlRascunho is not null;

    public void GravarRascunho(string cnf, string chave, string dhEmiTexto, string hashComando, string xml)
    {
        if (Estado != EstadoEmissaoNFe55.NumeroReservado || Numero is null)
            throw new NFe55Exception("O rascunho exige número reservado.");
        if (PossuiRascunho)
            throw new NFe55Exception("A emissão já possui rascunho.");

        Cnf = ExigirCnf(cnf);
        Chave = ExigirChave(chave);
        DhEmiTexto = ExigirDhEmi(dhEmiTexto);
        HashComando = ExigirHash(hashComando);
        XmlRascunho = ExigirXml(xml);
    }

    public void MarcarAssinada()
    {
        if (Estado != EstadoEmissaoNFe55.NumeroReservado || !PossuiRascunho)
            throw new NFe55Exception("A assinatura exige rascunho com número reservado.");

        Estado = EstadoEmissaoNFe55.Assinado;
    }

    public void MarcarAutorizada() => MarcarResultado(EstadoEmissaoNFe55.Autorizado);

    public void MarcarRejeitada() => MarcarResultado(EstadoEmissaoNFe55.Rejeitado);

    public void MarcarDenegada() => MarcarResultado(EstadoEmissaoNFe55.Denegado);

    private void MarcarResultado(EstadoEmissaoNFe55 estado)
    {
        if (Estado != EstadoEmissaoNFe55.Assinado)
            throw new NFe55Exception("O retorno da SEFAZ exige a emissão assinada.");
        Estado = estado;
    }

    public void ExigirMesmoComando(string hashComando)
    {
        if (!PossuiRascunho)
            throw new NFe55Exception("A emissão ainda não possui rascunho.");
        if (!string.Equals(HashComando, hashComando, StringComparison.Ordinal))
            throw new NFe55Exception("A emissão já possui rascunho de outro comando.");
    }

    public void SubstituirRascunho(string dhEmiTexto, string hashComando, string xml, bool transmitida)
    {
        if (!PossuiRascunho)
            throw new NFe55Exception("A substituição exige um rascunho já gravado.");
        if (transmitida)
            throw new NFe55Exception("A substituição não é permitida depois da transmissão.");
        if (!string.Equals(DhEmiTexto, dhEmiTexto, StringComparison.Ordinal))
            throw new NFe55Exception("A data de emissão fica congelada na primeira montagem.");

        HashComando = ExigirHash(hashComando);
        XmlRascunho = ExigirXml(xml);
    }

    private static string ExigirCnf(string cnf)
    {
        if (cnf is not { Length: 8 } || cnf.Any(c => c is < '0' or > '9'))
            throw new NFe55Exception("O cNF deve ter 8 dígitos.");
        return cnf;
    }

    private static string ExigirChave(string chave)
    {
        if (string.IsNullOrWhiteSpace(chave) || chave.Length != 44)
            throw new NFe55Exception("A chave de acesso deve ter 44 caracteres.");
        return chave;
    }

    private static string ExigirDhEmi(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new NFe55Exception("A data de emissão original é obrigatória.");
        return texto;
    }

    private static string ExigirHash(string hash)
    {
        if (hash is not { Length: 64 })
            throw new NFe55Exception("O hash do comando é obrigatório.");
        return hash;
    }

    private static string ExigirXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new NFe55Exception("O XML do rascunho é obrigatório.");
        return xml;
    }
}
