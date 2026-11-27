namespace AcaiPos.Management.Services;

public sealed class ProgramaFidelidade
{
    public bool Ativo { get; set; }
    public bool BloquearResgate { get; set; }
    public string TratamentoFiscal { get; set; } = "Pagamento";
    public string? Nome { get; set; }
    public string? Descricao { get; set; }
    public decimal Percentual { get; set; }
    public decimal ValorMinimoCompra { get; set; }
    public decimal? TetoPorVenda { get; set; }
    public int DiasLiberacao { get; set; }
    public int DiasValidade { get; set; } = 90;
    public decimal PercentualMaximoResgate { get; set; } = 100;
    public decimal ValorMinimoResgate { get; set; }
    public string NomeRegra { get; set; } = "Padrão";
}

public sealed class ClienteFidelidade
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? DocumentoMascarado { get; set; }
}

public sealed class CarteiraFidelidade
{
    public Guid ClienteId { get; set; }
    public string? ClienteNome { get; set; }
    public string? DocumentoMascarado { get; set; }
    public decimal Pendente { get; set; }
    public decimal Disponivel { get; set; }
    public decimal Reservado { get; set; }
    public decimal Devedor { get; set; }
    public DateTime ConsultadoEmUtc { get; set; }
}

public sealed class ExtratoFidelidade
{
    public List<LancamentoFidelidade> Lancamentos { get; set; } = [];
    public int Pagina { get; set; }
    public int Tamanho { get; set; }
    public int Total { get; set; }
}

public sealed class LancamentoFidelidade
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public DateTime CriadoEm { get; set; }
    public string? Motivo { get; set; }
    public string Resumo => $"{CriadoEm.ToLocalTime():dd/MM HH:mm} · {Tipo} · {Valor:C}" + (string.IsNullOrWhiteSpace(Motivo) ? "" : $" · {Motivo}");
}

public sealed class RelatorioFidelidade
{
    public decimal Concedido { get; set; }
    public decimal Resgatado { get; set; }
    public decimal Expirado { get; set; }
    public decimal Aberto { get; set; }
    public int ClientesComCarteira { get; set; }
    public int ClientesQueResgataram { get; set; }
    public int VendasQueGeraram { get; set; }
    public int VendasQueUsaram { get; set; }
    public decimal PercentualResgateSobreConcedido { get; set; }
}
