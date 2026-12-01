namespace AcaiPos.NFe55;

public sealed class SequenciaNFe55
{
    public const long NumeroMaximo = 999_999_999;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string CnpjEmitente { get; private set; } = string.Empty;
    public int Serie { get; private set; }
    public AmbienteNFe55 Ambiente { get; private set; }
    public long ProximoNumero { get; private set; }

    private SequenciaNFe55()
    {
    }

    public static SequenciaNFe55 Criar(Guid empresaId, string cnpjEmitente, int serie, AmbienteNFe55 ambiente)
    {
        if (empresaId == Guid.Empty)
            throw new NFe55Exception("A sequência exige a empresa.");

        return new SequenciaNFe55
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            CnpjEmitente = CnpjFiscal.Normalizar(cnpjEmitente),
            Serie = SerieNFe55.Validar(serie),
            Ambiente = ambiente,
            ProximoNumero = 1
        };
    }

    public long Reservar()
    {
        if (ProximoNumero < 1 || ProximoNumero > NumeroMaximo)
            throw new NFe55Exception("A sequência da NF-e 55 está esgotada.");

        var numero = ProximoNumero;
        ProximoNumero++;
        return numero;
    }
}
