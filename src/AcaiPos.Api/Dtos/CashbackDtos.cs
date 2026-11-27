using AcaiPos.Domain.Enums;

namespace AcaiPos.Api.Dtos;

public sealed class ProgramaCashbackPedido
{
    public string Nome { get; set; } = string.Empty;
    public string? Descricao { get; set; }
    public bool Ativo { get; set; }
    public bool BloquearResgate { get; set; }
    public TratamentoFiscalCashback TratamentoFiscal { get; set; } = TratamentoFiscalCashback.Pagamento;
    public string NomeRegra { get; set; } = "Padrão";
    public decimal Percentual { get; set; }
    public decimal ValorMinimoCompra { get; set; }
    public decimal? TetoPorVenda { get; set; }
    public int DiasLiberacao { get; set; }
    public int DiasValidade { get; set; } = 90;
    public decimal PercentualMaximoResgate { get; set; } = 100;
    public decimal ValorMinimoResgate { get; set; }
}

public sealed record ProgramaCashbackResposta(
    bool Ativo,
    bool BloquearResgate,
    TratamentoFiscalCashback TratamentoFiscal,
    string? Nome,
    string? Descricao,
    decimal Percentual,
    decimal ValorMinimoCompra,
    decimal? TetoPorVenda,
    int DiasLiberacao,
    int DiasValidade,
    decimal PercentualMaximoResgate,
    decimal ValorMinimoResgate);

public sealed record CarteiraCashbackResposta(
    Guid ClienteId,
    string? ClienteNome,
    string? DocumentoMascarado,
    decimal Pendente,
    decimal Disponivel,
    decimal Reservado,
    decimal Devedor,
    DateTime ConsultadoEmUtc,
    IReadOnlyList<CreditoProximoResposta> ProximosVencimentos);

public sealed record CreditoProximoResposta(Guid CreditoId, decimal Saldo, DateTime VenceEm);

public sealed record ExtratoCashbackResposta(
    IReadOnlyList<LancamentoCashbackResposta> Lancamentos,
    int Pagina = 1,
    int Tamanho = 20,
    int Total = 0);

public sealed record LancamentoCashbackResposta(
    Guid Id,
    TipoLancamentoCashback Tipo,
    decimal Valor,
    DateTime CriadoEm,
    Guid? VendaId,
    Guid? LojaId,
    string? Motivo);

public sealed class SimulacaoCashbackPedido
{
    public Guid? ClienteId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Desconto { get; set; }
    public decimal Acrescimo { get; set; }
    public decimal Cashback { get; set; }
}

public sealed record SimulacaoCashbackResposta(decimal Previsto, decimal MaximoResgatavel, TratamentoFiscalCashback? TratamentoFiscal);

public sealed class ReservaCashbackPedido
{
    public string Chave { get; set; } = string.Empty;
    public Guid ClienteId { get; set; }
    public decimal Valor { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Desconto { get; set; }
    public decimal Acrescimo { get; set; }
}

public sealed record ReservaCashbackResposta(
    Guid Id,
    decimal Valor,
    TratamentoFiscalCashback TratamentoFiscal,
    DateTime ExpiraEm,
    StatusReservaCashback Status);

public sealed class ConfirmacaoCashbackPedido
{
    public Guid VendaId { get; set; }
}

public sealed class AjusteCashbackPedido
{
    public Guid ClienteId { get; set; }
    public decimal Valor { get; set; }
    public string Motivo { get; set; } = string.Empty;
}

public sealed record RelatorioCashbackResposta(
    decimal Concedido,
    decimal Resgatado,
    decimal Expirado,
    decimal Aberto,
    int ClientesComCarteira,
    int ClientesQueResgataram,
    int VendasQueGeraram,
    int VendasQueUsaram,
    decimal PercentualResgateSobreConcedido);

public sealed record DivergenciaSaldoResposta(
    Guid CarteiraId,
    Guid ClienteId,
    decimal PendenteCarteira,
    decimal PendenteCreditos,
    decimal DisponivelCarteira,
    decimal DisponivelCreditos,
    decimal ReservadoCarteira,
    decimal ReservadoCreditos);

public sealed record ClienteCashbackResposta(Guid Id, string Nome, string? DocumentoMascarado);
