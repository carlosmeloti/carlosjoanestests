namespace AcaiPos.Domain.Enums;

public enum TratamentoFiscalCashback
{
    Pagamento = 0,
    Desconto = 1
}

public enum StatusReservaCashback
{
    Reservada = 0,
    Confirmada = 1,
    Liberada = 2,
    Expirada = 3
}

public enum TipoLancamentoCashback
{
    Credito = 0,
    Reserva = 1,
    Resgate = 2,
    LiberacaoReserva = 3,
    LiberacaoPendente = 4,
    Expiracao = 5,
    EstornoCredito = 6,
    EstornoResgate = 7,
    Compensacao = 8,
    Ajuste = 9
}
