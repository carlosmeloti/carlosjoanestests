using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public sealed class CashbackPrograma : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }
    public bool Ativo { get; private set; }
    public bool BloquearResgate { get; private set; }
    public TratamentoFiscalCashback TratamentoFiscal { get; private set; } = TratamentoFiscalCashback.Pagamento;
    public DateTime CriadoEm { get; private set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; private set; } = DateTime.UtcNow;

    private CashbackPrograma()
    {
    }

    public static CashbackPrograma Criar(
        Guid empresaId,
        string nome,
        string? descricao,
        bool ativo,
        bool bloquearResgate,
        TratamentoFiscalCashback tratamento)
    {
        var programa = new CashbackPrograma { EmpresaId = empresaId, CriadoEm = DateTime.UtcNow };
        programa.Atualizar(nome, descricao, ativo, bloquearResgate, tratamento);
        return programa;
    }

    public void Atualizar(
        string nome,
        string? descricao,
        bool ativo,
        bool bloquearResgate,
        TratamentoFiscalCashback tratamento)
    {
        if (EmpresaId == Guid.Empty)
            throw new DomainException("Empresa do programa é obrigatória.");
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do programa é obrigatório.");

        Nome = nome.Trim();
        Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        Ativo = ativo;
        BloquearResgate = bloquearResgate;
        TratamentoFiscal = tratamento;
        AtualizadoEm = DateTime.UtcNow;
    }
}

public sealed class CashbackRegra : Entity
{
    public Guid ProgramaId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public decimal Percentual { get; private set; }
    public decimal ValorMinimoCompra { get; private set; }
    public decimal? TetoPorVenda { get; private set; }
    public int DiasLiberacao { get; private set; }
    public int DiasValidade { get; private set; }
    public decimal PercentualMaximoResgate { get; private set; }
    public decimal ValorMinimoResgate { get; private set; }
    public DateTime VigenciaInicio { get; private set; }
    public DateTime? VigenciaFim { get; private set; }
    public bool Ativa { get; private set; }

    private CashbackRegra()
    {
    }

    public static CashbackRegra Criar(
        Guid programaId,
        string nome,
        decimal percentual,
        decimal valorMinimoCompra,
        decimal? tetoPorVenda,
        int diasLiberacao,
        int diasValidade,
        decimal percentualMaximoResgate,
        decimal valorMinimoResgate,
        DateTime vigenciaInicio)
    {
        if (programaId == Guid.Empty)
            throw new DomainException("Programa da regra é obrigatório.");
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome da regra é obrigatório.");
        if (percentual < 0 || percentual > 100)
            throw new DomainException("Percentual de cashback deve ficar entre 0 e 100.");
        if (valorMinimoCompra < 0 || valorMinimoResgate < 0)
            throw new DomainException("Valor mínimo não pode ser negativo.");
        if (tetoPorVenda is < 0)
            throw new DomainException("Teto por venda não pode ser negativo.");
        if (diasLiberacao < 0)
            throw new DomainException("Prazo de liberação não pode ser negativo.");
        if (diasValidade < 1)
            throw new DomainException("Prazo de validade deve ser de pelo menos um dia.");
        if (percentualMaximoResgate < 0 || percentualMaximoResgate > 100)
            throw new DomainException("Percentual máximo de resgate deve ficar entre 0 e 100.");

        return new CashbackRegra
        {
            ProgramaId = programaId,
            Nome = nome.Trim(),
            Percentual = decimal.Round(percentual, 2),
            ValorMinimoCompra = decimal.Round(valorMinimoCompra, 2),
            TetoPorVenda = tetoPorVenda is null ? null : decimal.Round(tetoPorVenda.Value, 2),
            DiasLiberacao = diasLiberacao,
            DiasValidade = diasValidade,
            PercentualMaximoResgate = decimal.Round(percentualMaximoResgate, 2),
            ValorMinimoResgate = decimal.Round(valorMinimoResgate, 2),
            VigenciaInicio = vigenciaInicio,
            Ativa = true
        };
    }

    public void Encerrar(DateTime quando)
    {
        Ativa = false;
        VigenciaFim = quando;
    }

    public bool Cobre(DateTime instante)
        => instante >= VigenciaInicio && (VigenciaFim is null || instante < VigenciaFim);
}

public sealed class CashbackCarteira : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid ClienteId { get; private set; }
    public decimal Pendente { get; private set; }
    public decimal Disponivel { get; private set; }
    public decimal Reservado { get; private set; }
    public decimal Devedor { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    private CashbackCarteira()
    {
    }

    public static CashbackCarteira Abrir(Guid empresaId, Guid clienteId)
    {
        if (empresaId == Guid.Empty || clienteId == Guid.Empty)
            throw new DomainException("Carteira exige empresa e cliente.");

        var agora = DateTime.UtcNow;
        return new CashbackCarteira
        {
            EmpresaId = empresaId,
            ClienteId = clienteId,
            CriadoEm = agora,
            AtualizadoEm = agora
        };
    }

    public void CreditarPendente(decimal valor)
    {
        ExigirPositivo(valor);
        Pendente += valor;
        Tocar();
    }

    public void CreditarDisponivel(decimal valor)
    {
        ExigirPositivo(valor);
        Disponivel += valor;
        Tocar();
    }

    public void Promover(decimal valor)
    {
        Exigir(Pendente, valor);
        Pendente -= valor;
        Disponivel += valor;
        Tocar();
    }

    public void ConsumirDisponivel(decimal valor)
    {
        Exigir(Disponivel, valor);
        Disponivel -= valor;
        Tocar();
    }

    public void Reservar(decimal valor)
    {
        Exigir(Disponivel, valor);
        Disponivel -= valor;
        Reservado += valor;
        Tocar();
    }

    public void LiberarReserva(decimal valor)
    {
        Exigir(Reservado, valor);
        Reservado -= valor;
        Disponivel += valor;
        Tocar();
    }

    public void ConfirmarReserva(decimal valor)
    {
        Exigir(Reservado, valor);
        Reservado -= valor;
        Tocar();
    }

    public void ExpirarDisponivel(decimal valor) => ConsumirDisponivel(valor);

    public void ExpirarPendente(decimal valor)
    {
        Exigir(Pendente, valor);
        Pendente -= valor;
        Tocar();
    }

    public void LancarDevedor(decimal valor)
    {
        ExigirPositivo(valor);
        Devedor += valor;
        Tocar();
    }

    public decimal Compensar(decimal valor)
    {
        if (valor < 0)
            throw new DomainException("Compensação não pode ser negativa.");
        var usado = valor < Devedor ? valor : Devedor;
        Devedor -= usado;
        Tocar();
        return decimal.Round(usado, 2);
    }

    private static void ExigirPositivo(decimal valor)
    {
        if (valor < 0)
            throw new DomainException("Movimento de cashback não pode ser negativo.");
    }

    private static void Exigir(decimal saldo, decimal valor)
    {
        if (valor < 0 || saldo < valor)
            throw new DomainException("Saldo de cashback insuficiente.");
    }

    private void Tocar() => AtualizadoEm = DateTime.UtcNow;
}

public sealed class CashbackCredito : Entity
{
    public Guid CarteiraId { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid ClienteId { get; private set; }
    public Guid VendaId { get; private set; }
    public Guid LojaId { get; private set; }
    public Guid RegraId { get; private set; }
    public decimal ValorOriginal { get; private set; }
    public decimal SaldoLivre { get; private set; }
    public decimal Reservado { get; private set; }
    public decimal Consumido { get; private set; }
    public decimal Estornado { get; private set; }
    public decimal Expirado { get; private set; }
    public decimal Percentual { get; private set; }
    public decimal BaseElegivel { get; private set; }
    public DateTime LiberarEm { get; private set; }
    public DateTime VenceEm { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public bool AguardandoLiberacao { get; private set; }

    private CashbackCredito()
    {
    }

    public static CashbackCredito Conceder(
        Guid carteiraId,
        Guid empresaId,
        Guid clienteId,
        Guid vendaId,
        Guid lojaId,
        Guid regraId,
        decimal valor,
        decimal percentual,
        decimal baseElegivel,
        DateTime liberarEm,
        DateTime venceEm,
        bool aguardandoLiberacao)
    {
        if (valor <= 0)
            throw new DomainException("Crédito de cashback deve ser positivo.");

        return new CashbackCredito
        {
            CarteiraId = carteiraId,
            EmpresaId = empresaId,
            ClienteId = clienteId,
            VendaId = vendaId,
            LojaId = lojaId,
            RegraId = regraId,
            ValorOriginal = valor,
            SaldoLivre = valor,
            Percentual = percentual,
            BaseElegivel = baseElegivel,
            LiberarEm = liberarEm,
            VenceEm = venceEm,
            CriadoEm = DateTime.UtcNow,
            AguardandoLiberacao = aguardandoLiberacao
        };
    }

    public void LiberarAguardo() => AguardandoLiberacao = false;

    public bool Liberado(DateTime agora) => agora >= LiberarEm;
    public bool Vencido(DateTime agora) => agora >= VenceEm;

    public decimal Tomar(decimal valor)
    {
        var tomado = valor < SaldoLivre ? valor : SaldoLivre;
        SaldoLivre -= tomado;
        Reservado += tomado;
        return tomado;
    }

    public void Confirmar(decimal valor)
    {
        if (valor > Reservado)
            throw new DomainException("Reserva do crédito não cobre a confirmação.");
        Reservado -= valor;
        Consumido += valor;
    }

    public void Devolver(decimal valor)
    {
        if (valor > Reservado)
            throw new DomainException("Reserva do crédito não cobre a devolução.");
        Reservado -= valor;
        SaldoLivre += valor;
    }

    public decimal ExpirarLivre()
    {
        var valor = SaldoLivre;
        Expirado += valor;
        SaldoLivre = 0;
        return valor;
    }

    public decimal EstornarLivre()
    {
        var valor = SaldoLivre;
        Estornado += valor;
        SaldoLivre = 0;
        return valor;
    }

    public void RestaurarConsumo(decimal valor, bool expirado)
    {
        if (valor > Consumido)
            throw new DomainException("Consumo do crédito não cobre a restauração.");
        Consumido -= valor;
        if (expirado)
            Expirado += valor;
        else
            SaldoLivre += valor;
    }
}

public sealed class CashbackLancamento : Entity
{
    public Guid CarteiraId { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid? LojaId { get; private set; }
    public Guid? VendaId { get; private set; }
    public Guid? CreditoId { get; private set; }
    public Guid? ReservaId { get; private set; }
    public TipoLancamentoCashback Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public string ChaveIdempotencia { get; private set; } = string.Empty;
    public string Origem { get; private set; } = string.Empty;
    public Guid? UsuarioId { get; private set; }
    public Guid? TerminalId { get; private set; }
    public string? Motivo { get; private set; }
    public DateTime CriadoEm { get; private set; }

    private CashbackLancamento()
    {
    }

    public static CashbackLancamento Registrar(
        Guid carteiraId,
        Guid empresaId,
        Guid? lojaId,
        Guid? vendaId,
        Guid? creditoId,
        Guid? reservaId,
        TipoLancamentoCashback tipo,
        decimal valor,
        string chave,
        string origem,
        Guid? usuarioId,
        Guid? terminalId,
        string? motivo)
    {
        if (string.IsNullOrWhiteSpace(chave))
            throw new DomainException("Chave de idempotência é obrigatória.");
        if (valor < 0)
            throw new DomainException("Lançamento de cashback não pode ser negativo.");

        return new CashbackLancamento
        {
            CarteiraId = carteiraId,
            EmpresaId = empresaId,
            LojaId = lojaId,
            VendaId = vendaId,
            CreditoId = creditoId,
            ReservaId = reservaId,
            Tipo = tipo,
            Valor = decimal.Round(valor, 2),
            ChaveIdempotencia = chave.Trim(),
            Origem = string.IsNullOrWhiteSpace(origem) ? "api" : origem.Trim(),
            UsuarioId = usuarioId,
            TerminalId = terminalId,
            Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim(),
            CriadoEm = DateTime.UtcNow
        };
    }
}

public sealed class CashbackReserva : Entity
{
    public Guid CarteiraId { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid ClienteId { get; private set; }
    public Guid LojaId { get; private set; }
    public Guid? TerminalId { get; private set; }
    public decimal Valor { get; private set; }
    public TratamentoFiscalCashback TratamentoFiscal { get; private set; }
    public StatusReservaCashback Status { get; private set; }
    public string ChaveIdempotencia { get; private set; } = string.Empty;
    public DateTime ExpiraEm { get; private set; }
    public Guid? VendaId { get; private set; }
    public DateTime CriadoEm { get; private set; }

    private CashbackReserva()
    {
    }

    public static CashbackReserva Abrir(
        Guid carteiraId,
        Guid empresaId,
        Guid clienteId,
        Guid lojaId,
        Guid? terminalId,
        decimal valor,
        TratamentoFiscalCashback tratamento,
        string chave,
        DateTime expiraEm)
    {
        if (valor <= 0)
            throw new DomainException("Reserva de cashback deve ser positiva.");
        if (string.IsNullOrWhiteSpace(chave))
            throw new DomainException("Chave da reserva é obrigatória.");

        return new CashbackReserva
        {
            CarteiraId = carteiraId,
            EmpresaId = empresaId,
            ClienteId = clienteId,
            LojaId = lojaId,
            TerminalId = terminalId,
            Valor = valor,
            TratamentoFiscal = tratamento,
            Status = StatusReservaCashback.Reservada,
            ChaveIdempotencia = chave.Trim(),
            ExpiraEm = expiraEm,
            CriadoEm = DateTime.UtcNow
        };
    }

    public void Confirmar(Guid vendaId)
    {
        if (Status != StatusReservaCashback.Reservada)
            throw new DomainException("Somente reserva aberta pode ser confirmada.");
        if (vendaId == Guid.Empty)
            throw new DomainException("Venda da confirmação é obrigatória.");
        Status = StatusReservaCashback.Confirmada;
        VendaId = vendaId;
    }

    public void Liberar()
    {
        if (Status != StatusReservaCashback.Reservada)
            throw new DomainException("Somente reserva aberta pode ser liberada.");
        Status = StatusReservaCashback.Liberada;
    }

    public void Expirar()
    {
        if (Status != StatusReservaCashback.Reservada)
            throw new DomainException("Somente reserva aberta pode expirar.");
        Status = StatusReservaCashback.Expirada;
    }
}

public sealed class CashbackAlocacao : Entity
{
    public Guid ReservaId { get; private set; }
    public Guid CreditoId { get; private set; }
    public decimal Valor { get; private set; }

    private CashbackAlocacao()
    {
    }

    public static CashbackAlocacao Criar(Guid reservaId, Guid creditoId, decimal valor)
    {
        if (reservaId == Guid.Empty || creditoId == Guid.Empty || valor <= 0)
            throw new DomainException("Alocação de cashback inválida.");
        return new CashbackAlocacao { ReservaId = reservaId, CreditoId = creditoId, Valor = valor };
    }
}

public sealed class CashbackPendencia : Entity
{
    public Guid VendaId { get; private set; }
    public string Motivo { get; private set; } = string.Empty;
    public int Tentativas { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public DateTime? ResolvidaEm { get; private set; }

    private CashbackPendencia()
    {
    }

    public static CashbackPendencia Abrir(Guid vendaId, string motivo)
        => new()
        {
            VendaId = vendaId,
            Motivo = string.IsNullOrWhiteSpace(motivo) ? "pendente" : motivo.Trim(),
            CriadaEm = DateTime.UtcNow
        };

    public void RegistrarTentativa(string motivo)
    {
        Tentativas++;
        Motivo = string.IsNullOrWhiteSpace(motivo) ? Motivo : motivo.Trim();
    }

    public void Resolver() => ResolvidaEm = DateTime.UtcNow;

    public void Reabrir(string motivo)
    {
        ResolvidaEm = null;
        RegistrarTentativa(motivo);
    }
}

public sealed class CashbackDivergencia : Entity
{
    public Guid VendaId { get; private set; }
    public Guid? ReservaId { get; private set; }
    public Guid LojaId { get; private set; }
    public decimal Valor { get; private set; }
    public decimal Coberto { get; private set; }
    public decimal Descoberto { get; private set; }
    public DateTime CriadaEm { get; private set; }

    private CashbackDivergencia()
    {
    }

    public static CashbackDivergencia Registrar(
        Guid vendaId,
        Guid? reservaId,
        Guid lojaId,
        decimal valor,
        decimal coberto,
        decimal descoberto)
        => new()
        {
            VendaId = vendaId,
            ReservaId = reservaId,
            LojaId = lojaId,
            Valor = valor,
            Coberto = coberto,
            Descoberto = descoberto,
            CriadaEm = DateTime.UtcNow
        };
}
