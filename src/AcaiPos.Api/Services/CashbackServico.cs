using System.Collections.Concurrent;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Cashback;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class CashbackServico
{
    public static readonly TimeSpan ValidadeReserva = TimeSpan.FromHours(2);
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Travas = new();

    private readonly CentralDbContext _db;
    private readonly ILogger<CashbackServico> _logger;

    public CashbackServico(CentralDbContext db, ILogger<CashbackServico> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<ProgramaCashbackResposta> ObterProgramaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var programa = await _db.CashbackProgramas.FirstOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        if (programa is null)
            return new ProgramaCashbackResposta(false, false, TratamentoFiscalCashback.Pagamento, null, null, 0, 0, null, 0, 0, 0, 0);

        var regra = await RegraAtualAsync(programa.Id, cancellationToken);
        return ParaResposta(programa, regra);
    }

    public async Task<ProgramaCashbackResposta> SalvarProgramaAsync(
        Guid lojaId,
        ProgramaCashbackPedido pedido,
        CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var programa = await _db.CashbackProgramas.FirstOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        if (programa is null)
        {
            programa = CashbackPrograma.Criar(empresaId, pedido.Nome, pedido.Descricao, pedido.Ativo, pedido.BloquearResgate, pedido.TratamentoFiscal);
            _db.CashbackProgramas.Add(programa);
        }
        else
        {
            programa.Atualizar(pedido.Nome, pedido.Descricao, pedido.Ativo, pedido.BloquearResgate, pedido.TratamentoFiscal);
        }

        var agora = DateTime.UtcNow;
        var vigentes = await _db.CashbackRegras.Where(item => item.ProgramaId == programa.Id && item.Ativa).ToListAsync(cancellationToken);
        foreach (var vigente in vigentes)
            vigente.Encerrar(agora);

        var regra = CashbackRegra.Criar(
            programa.Id,
            string.IsNullOrWhiteSpace(pedido.NomeRegra) ? "Padrão" : pedido.NomeRegra,
            pedido.Percentual,
            pedido.ValorMinimoCompra,
            pedido.TetoPorVenda,
            pedido.DiasLiberacao,
            pedido.DiasValidade,
            pedido.PercentualMaximoResgate,
            pedido.ValorMinimoResgate,
            agora);
        _db.CashbackRegras.Add(regra);
        await _db.SaveChangesAsync(cancellationToken);
        return ParaResposta(programa, regra);
    }

    public async Task<PaginaGestao<ClienteCashbackResposta>> BuscarClientesAsync(
        Guid lojaId,
        string? termo,
        int pagina,
        int tamanho,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, null);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = _db.Clientes.Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null);
        if (pedido.Termo is string texto)
        {
            var digitos = new string(texto.Where(char.IsDigit).ToArray());
            consulta = digitos.Length > 0 && digitos.Length == texto.Count(caracter => !char.IsWhiteSpace(caracter))
                ? consulta.Where(item =>
                    (item.Telefone != null && item.Telefone.Contains(digitos))
                    || (item.Documento != null && item.Documento.Contains(digitos)))
                : consulta.Where(item => item.Nome.Contains(texto));
        }

        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.Nome),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        return new PaginaGestao<ClienteCashbackResposta>
        {
            Itens = paginaItens.Itens.Select(item => new ClienteCashbackResposta(item.Id, item.Nome, Mascarar(item.Documento))).ToList(),
            Pagina = paginaItens.Pagina,
            Tamanho = paginaItens.Tamanho,
            Total = paginaItens.Total
        };
    }

    public async Task<CarteiraCashbackResposta> ConsultarAsync(Guid lojaId, Guid clienteId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        await ExigirClienteAsync(empresaId, clienteId, cancellationToken);
        var carteira = await ObterOuAbrirCarteiraAsync(empresaId, clienteId, cancellationToken);
        await AplicarNaCarteiraAsync(carteira, DateTime.UtcNow, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await MontarCarteiraAsync(carteira, cancellationToken);
    }

    public async Task<ExtratoCashbackResposta> ExtratoAsync(
        Guid lojaId,
        Guid clienteId,
        int pagina,
        int tamanho,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, null, null);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var carteira = await _db.CashbackCarteiras.FirstOrDefaultAsync(
            item => item.EmpresaId == empresaId && item.ClienteId == clienteId,
            cancellationToken);
        if (carteira is null)
            return new ExtratoCashbackResposta([], pedido.Pagina, pedido.Tamanho, 0);

        var consulta = _db.CashbackLancamentos
            .Where(item => item.CarteiraId == carteira.Id)
            .OrderByDescending(item => item.CriadoEm);
        var paginaItens = await ConsultaPagina.MaterializarAsync(consulta, pedido.Pagina, pedido.Tamanho, cancellationToken);
        return new ExtratoCashbackResposta(
            paginaItens.Itens.Select(item => new LancamentoCashbackResposta(
                item.Id,
                item.Tipo,
                item.Valor,
                item.CriadoEm,
                item.VendaId,
                item.LojaId,
                item.Motivo)).ToList(),
            paginaItens.Pagina,
            paginaItens.Tamanho,
            paginaItens.Total);
    }

    public async Task<SimulacaoCashbackResposta> SimularAsync(Guid lojaId, SimulacaoCashbackPedido pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var (programa, regra) = await ProgramaERegraAsync(empresaId, DateTime.UtcNow, cancellationToken);
        var previsto = 0m;
        if (programa is { Ativo: true } && regra is not null && pedido.ClienteId is Guid)
        {
            var baseElegivel = CashbackCalculo.BaseElegivel(pedido.Subtotal, pedido.Desconto, pedido.Cashback);
            previsto = CashbackCalculo.Concessao(baseElegivel, regra.Percentual, regra.ValorMinimoCompra, regra.TetoPorVenda);
        }

        var maximo = 0m;
        if (pedido.ClienteId is Guid cliente && programa is not null && PodeResgatar(programa))
        {
            var carteira = await _db.CashbackCarteiras.FirstOrDefaultAsync(
                item => item.EmpresaId == empresaId && item.ClienteId == cliente,
                cancellationToken);
            if (carteira is not null && regra is not null)
            {
                await AplicarNaCarteiraAsync(carteira, DateTime.UtcNow, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                maximo = carteira.Devedor > 0
                    ? 0
                    : CashbackCalculo.MaximoResgate(carteira.Disponivel, pedido.Subtotal, pedido.Desconto, regra.PercentualMaximoResgate, regra.ValorMinimoResgate);
            }
        }

        return new SimulacaoCashbackResposta(previsto, maximo, programa?.TratamentoFiscal);
    }

    public async Task<ReservaCashbackResposta> ReservarAsync(
        Guid lojaId,
        Guid? terminalId,
        ReservaCashbackPedido pedido,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pedido.Chave))
            throw new RecusaApiException("Chave da reserva é obrigatória.");

        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var existente = await _db.CashbackReservas.FirstOrDefaultAsync(item => item.ChaveIdempotencia == pedido.Chave.Trim(), cancellationToken);
        if (existente is not null)
        {
            if (existente.EmpresaId != empresaId || existente.ClienteId != pedido.ClienteId)
                throw new RecusaApiException("Chave de reserva já usada.");
            return ParaReserva(existente);
        }

        var (programa, regra) = await ProgramaERegraAsync(empresaId, DateTime.UtcNow, cancellationToken);
        if (programa is null || regra is null || !PodeResgatar(programa))
            throw new RecusaApiException("Resgate de cashback indisponível.");

        await ExigirClienteAsync(empresaId, pedido.ClienteId, cancellationToken);
        var valor = CashbackCalculo.Dinheiro(pedido.Valor);
        if (valor < 0.01m)
            throw new RecusaApiException("Valor de cashback deve ser positivo.");

        var carteira = await ObterOuAbrirCarteiraAsync(empresaId, pedido.ClienteId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var trava = Travas.GetOrAdd(carteira.Id, _ => new SemaphoreSlim(1, 1));
        await trava.WaitAsync(cancellationToken);
        try
        {
            await using var transacao = await _db.Database.BeginTransactionAsync(cancellationToken);
            await AplicarNaCarteiraAsync(carteira, DateTime.UtcNow, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            carteira = await TravarCarteiraAsync(carteira.Id, cancellationToken);

            if (carteira.Devedor > 0)
                throw new RecusaApiException("Cashback bloqueado até compensar o saldo em aberto.");

            var maximo = CashbackCalculo.MaximoResgate(
                carteira.Disponivel,
                pedido.Subtotal,
                pedido.Desconto,
                regra.PercentualMaximoResgate,
                regra.ValorMinimoResgate);
            if (valor > carteira.Disponivel)
                throw new RecusaApiException("Saldo de cashback insuficiente.");
            if (valor > maximo)
                throw new RecusaApiException("Cashback acima do limite desta venda.");

            var agora = DateTime.UtcNow;
            var reserva = CashbackReserva.Abrir(
                carteira.Id,
                empresaId,
                pedido.ClienteId,
                lojaId,
                terminalId,
                valor,
                programa.TratamentoFiscal,
                pedido.Chave,
                agora.Add(ValidadeReserva));
            var restante = await AlocarAsync(carteira, reserva, valor, agora, cancellationToken);
            if (restante > 0.009m)
                throw new RecusaApiException("Saldo de cashback inconsistente.");

            carteira.Reservar(valor);
            _db.CashbackReservas.Add(reserva);
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, lojaId, null, null, reserva.Id, TipoLancamentoCashback.Reserva, valor,
                $"reserva:{reserva.Id}", "pdv", null, terminalId, null));
            await _db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
            return ParaReserva(reserva);
        }
        finally
        {
            trava.Release();
        }
    }

    public async Task<ReservaCashbackResposta> ConfirmarAsync(Guid lojaId, Guid reservaId, Guid vendaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var reserva = await _db.CashbackReservas.FirstOrDefaultAsync(item => item.Id == reservaId, cancellationToken)
            ?? throw new RecusaApiException("Reserva não encontrada.", StatusCodes.Status404NotFound);
        if (reserva.EmpresaId != empresaId)
            throw new RecusaApiException("Reserva fora da empresa.");
        if (reserva.Status == StatusReservaCashback.Confirmada && reserva.VendaId == vendaId)
            return ParaReserva(reserva);
        if (reserva.Status != StatusReservaCashback.Reservada)
            throw new RecusaApiException("Reserva não está aberta.");
        if (reserva.ExpiraEm <= DateTime.UtcNow)
            throw new RecusaApiException("Reserva expirada.");

        await ConfirmarReservaAsync(reserva, vendaId, "pdv", null, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return ParaReserva(reserva);
    }

    public async Task<ReservaCashbackResposta> CancelarReservaAsync(Guid lojaId, Guid reservaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var reserva = await _db.CashbackReservas.FirstOrDefaultAsync(item => item.Id == reservaId, cancellationToken)
            ?? throw new RecusaApiException("Reserva não encontrada.", StatusCodes.Status404NotFound);
        if (reserva.EmpresaId != empresaId)
            throw new RecusaApiException("Reserva fora da empresa.");
        if (reserva.Status is StatusReservaCashback.Liberada or StatusReservaCashback.Expirada)
            return ParaReserva(reserva);
        if (reserva.Status != StatusReservaCashback.Reservada)
            throw new RecusaApiException("Reserva já confirmada.");

        var carteira = await _db.CashbackCarteiras.FirstAsync(item => item.Id == reserva.CarteiraId, cancellationToken);
        await DevolverReservaAsync(reserva, carteira, StatusReservaCashback.Liberada, DateTime.UtcNow, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return ParaReserva(reserva);
    }

    public async Task AjustarAsync(Guid lojaId, Guid usuarioId, AjusteCashbackPedido pedido, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pedido.Motivo) || pedido.Motivo.Trim().Length < 10)
            throw new RecusaApiException("Ajuste exige justificativa.");
        var valor = CashbackCalculo.Dinheiro(pedido.Valor);
        if (valor == 0)
            throw new RecusaApiException("Valor do ajuste é obrigatório.");

        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        await ExigirClienteAsync(empresaId, pedido.ClienteId, cancellationToken);
        var carteira = await ObterOuAbrirCarteiraAsync(empresaId, pedido.ClienteId, cancellationToken);
        await AplicarNaCarteiraAsync(carteira, DateTime.UtcNow, cancellationToken);
        var chave = $"ajuste:{Guid.NewGuid()}";
        if (valor > 0)
        {
            var agora = DateTime.UtcNow;
            var credito = CashbackCredito.Conceder(
                carteira.Id, empresaId, pedido.ClienteId, Guid.NewGuid(), lojaId, Guid.Empty,
                valor, 0, 0, agora, agora.AddYears(5), false);
            _db.CashbackCreditos.Add(credito);
            carteira.CreditarDisponivel(valor);
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, lojaId, null, credito.Id, null, TipoLancamentoCashback.Ajuste, valor,
                chave, "gestao", usuarioId, null, pedido.Motivo));
        }
        else
        {
            var debito = -valor;
            if (carteira.Disponivel < debito)
                throw new RecusaApiException("Saldo disponível não cobre o ajuste.");
            var restante = await DebitarLivreAsync(carteira, debito, DateTime.UtcNow, cancellationToken);
            if (restante > 0.009m)
                throw new RecusaApiException("Saldo disponível não cobre o ajuste.");
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, lojaId, null, null, null, TipoLancamentoCashback.Ajuste, debito,
                chave, "gestao", usuarioId, null, pedido.Motivo));
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<RelatorioCashbackResposta> RelatorioAsync(
        Guid lojaId,
        DateTime de,
        DateTime ate,
        Guid? lojaFiltro,
        CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = _db.CashbackLancamentos.Where(item =>
            item.EmpresaId == empresaId && item.CriadoEm >= de && item.CriadoEm < ate);
        if (lojaFiltro is Guid loja)
            consulta = consulta.Where(item => item.LojaId == loja);

        var linhas = await consulta.ToListAsync(cancellationToken);
        var concedido = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Credito).Sum(item => item.Valor);
        var resgatado = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Resgate).Sum(item => item.Valor);
        var expirado = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Expiracao).Sum(item => item.Valor);
        var carteiras = await _db.CashbackCarteiras.Where(item => item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        var aberto = carteiras.Sum(item => item.Pendente + item.Disponivel);
        var clientesResgate = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Resgate).Select(item => item.CarteiraId).Distinct().Count();
        var vendasGeraram = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Credito && item.VendaId is not null).Select(item => item.VendaId).Distinct().Count();
        var vendasUsaram = linhas.Where(item => item.Tipo == TipoLancamentoCashback.Resgate && item.VendaId is not null).Select(item => item.VendaId).Distinct().Count();
        var percentual = concedido <= 0 ? 0 : CashbackCalculo.Dinheiro(resgatado * 100m / concedido);
        return new RelatorioCashbackResposta(
            concedido,
            resgatado,
            expirado,
            aberto,
            carteiras.Count,
            clientesResgate,
            vendasGeraram,
            vendasUsaram,
            percentual);
    }

    public async Task<IReadOnlyList<DivergenciaSaldoResposta>> ConciliarSaldosAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var carteiras = await _db.CashbackCarteiras.Where(item => item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        var saida = new List<DivergenciaSaldoResposta>();
        foreach (var carteira in carteiras)
        {
            var creditos = await _db.CashbackCreditos.Where(item => item.CarteiraId == carteira.Id).ToListAsync(cancellationToken);
            var agora = DateTime.UtcNow;
            var pendente = creditos.Where(item => item.AguardandoLiberacao && !item.Vencido(agora)).Sum(item => item.SaldoLivre);
            var disponivel = creditos.Where(item => !item.AguardandoLiberacao && !item.Vencido(agora)).Sum(item => item.SaldoLivre);
            var reservado = creditos.Sum(item => item.Reservado);
            if (Diferente(pendente, carteira.Pendente) || Diferente(disponivel, carteira.Disponivel) || Diferente(reservado, carteira.Reservado))
            {
                saida.Add(new DivergenciaSaldoResposta(
                    carteira.Id, carteira.ClienteId, carteira.Pendente, pendente, carteira.Disponivel, disponivel, carteira.Reservado, reservado));
            }
        }

        return saida;
    }

    public async Task ConciliarVendaAsync(Sale venda, CancellationToken cancellationToken)
    {
        try
        {
            await ConciliarInternoAsync(venda, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cashback da venda {VendaId} ficou pendente.", venda.Id);
            try
            {
                await MarcarPendenciaAsync(venda.Id, "falha", cancellationToken);
            }
            catch (Exception pendencia)
            {
                _logger.LogError(pendencia, "Não foi possível gravar a pendência de cashback da venda {VendaId}.", venda.Id);
            }
        }
    }

    public async Task AplicarVencimentosAsync(CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var carteiras = await _db.CashbackCarteiras.ToListAsync(cancellationToken);
        foreach (var carteira in carteiras)
            await AplicarNaCarteiraAsync(carteira, agora, cancellationToken);

        var reservas = await _db.CashbackReservas
            .Where(item => item.Status == StatusReservaCashback.Reservada && item.ExpiraEm <= agora)
            .ToListAsync(cancellationToken);
        foreach (var reserva in reservas)
        {
            var carteira = carteiras.FirstOrDefault(item => item.Id == reserva.CarteiraId)
                ?? await _db.CashbackCarteiras.FirstAsync(item => item.Id == reserva.CarteiraId, cancellationToken);
            await DevolverReservaAsync(reserva, carteira, StatusReservaCashback.Expirada, agora, cancellationToken);
        }

        var pendencias = await _db.CashbackPendencias.Where(item => item.ResolvidaEm == null).ToListAsync(cancellationToken);
        foreach (var pendencia in pendencias)
        {
            var venda = await _db.Sales.Include(item => item.Payments).FirstOrDefaultAsync(item => item.Id == pendencia.VendaId, cancellationToken);
            if (venda is null)
                continue;
            await ConciliarInternoAsync(venda, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task ConciliarInternoAsync(Sale venda, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, venda.StoreId, cancellationToken);
        if (venda.Status == SaleStatus.Cancelled)
        {
            await EstornarVendaAsync(venda, empresaId, cancellationToken);
            await ResolverPendenciaAsync(venda.Id, cancellationToken);
            return;
        }

        if (venda.Status != SaleStatus.Completed)
            return;

        await ConfirmarPelaVendaAsync(venda, empresaId, cancellationToken);
        await ConcederAsync(venda, empresaId, cancellationToken);
        await ResolverPendenciaAsync(venda.Id, cancellationToken);
    }

    private async Task ConcederAsync(Sale venda, Guid empresaId, CancellationToken cancellationToken)
    {
        var chave = $"concessao:{venda.Id}";
        if (await ExisteChaveAsync(chave, cancellationToken))
            return;
        if (venda.ClienteId is not Guid clienteId)
            return;

        var cliente = await _db.Clientes.FirstOrDefaultAsync(item => item.Id == clienteId, cancellationToken);
        if (cliente is null || _db.Entry(cliente).Property<Guid>("EmpresaId").CurrentValue != empresaId)
        {
            await MarcarPendenciaAsync(venda.Id, "cliente ausente", cancellationToken);
            return;
        }

        var (programa, regra) = await ProgramaERegraAsync(empresaId, venda.SoldAt, cancellationToken);
        if (programa is not { Ativo: true } || regra is null)
            return;

        var cashback = ValorCashback(venda);
        var baseElegivel = CashbackCalculo.BaseElegivel(venda.Subtotal, venda.DiscountAmount, cashback);
        var valor = CashbackCalculo.Concessao(baseElegivel, regra.Percentual, regra.ValorMinimoCompra, regra.TetoPorVenda);
        if (valor < 0.01m)
            return;

        var carteira = await ObterOuAbrirCarteiraAsync(empresaId, clienteId, cancellationToken);
        var compensado = carteira.Compensar(valor);
        if (compensado > 0)
        {
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, venda.StoreId, venda.Id, null, null, TipoLancamentoCashback.Compensacao, compensado,
                $"compensacao:{venda.Id}", "lote", null, venda.TerminalId, null));
        }

        var liquido = CashbackCalculo.Dinheiro(valor - compensado);
        Guid? creditoId = null;
        if (liquido >= 0.01m)
        {
            var liberarEm = venda.SoldAt.AddDays(regra.DiasLiberacao);
            var aguardando = liberarEm > DateTime.UtcNow;
            var credito = CashbackCredito.Conceder(
                carteira.Id, empresaId, clienteId, venda.Id, venda.StoreId, regra.Id,
                liquido, regra.Percentual, baseElegivel, liberarEm, liberarEm.AddDays(regra.DiasValidade), aguardando);
            _db.CashbackCreditos.Add(credito);
            creditoId = credito.Id;
            if (aguardando)
                carteira.CreditarPendente(liquido);
            else
                carteira.CreditarDisponivel(liquido);
        }

        _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
            carteira.Id, empresaId, venda.StoreId, venda.Id, creditoId, null, TipoLancamentoCashback.Credito, valor,
            chave, "lote", null, venda.TerminalId, null));
    }

    private async Task EstornarVendaAsync(Sale venda, Guid empresaId, CancellationToken cancellationToken)
    {
        var concessao = await _db.CashbackLancamentos.FirstOrDefaultAsync(
            item => item.ChaveIdempotencia == $"concessao:{venda.Id}",
            cancellationToken);
        if (concessao is not null && !await ExisteChaveAsync($"estorno-concessao:{venda.Id}", cancellationToken))
        {
            var carteira = await _db.CashbackCarteiras.FirstAsync(item => item.Id == concessao.CarteiraId, cancellationToken);
            var compensacao = await _db.CashbackLancamentos.FirstOrDefaultAsync(
                item => item.ChaveIdempotencia == $"compensacao:{venda.Id}",
                cancellationToken);
            if (compensacao is not null)
                carteira.LancarDevedor(compensacao.Valor);

            var credito = await _db.CashbackCreditos.FirstOrDefaultAsync(item => item.VendaId == venda.Id, cancellationToken);
            decimal livre = 0;
            decimal descoberto = 0;
            if (credito is not null)
            {
                var aguardando = credito.AguardandoLiberacao;
                livre = credito.EstornarLivre();
                descoberto = credito.Reservado + credito.Consumido;
                if (livre > 0)
                {
                    if (aguardando)
                        carteira.ExpirarPendente(livre);
                    else
                        carteira.ConsumirDisponivel(livre);
                }

                if (descoberto > 0)
                    carteira.LancarDevedor(descoberto);
            }

            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, venda.StoreId, venda.Id, credito?.Id, null, TipoLancamentoCashback.EstornoCredito,
                livre + descoberto + (compensacao?.Valor ?? 0),
                $"estorno-concessao:{venda.Id}", "lote", null, venda.TerminalId, venda.CancellationReason));
        }

        var reserva = await _db.CashbackReservas.FirstOrDefaultAsync(
            item => item.VendaId == venda.Id && item.Status == StatusReservaCashback.Confirmada,
            cancellationToken);
        if (reserva is null || await ExisteChaveAsync($"estorno-resgate:{venda.Id}", cancellationToken))
            return;

        var carteiraResgate = await _db.CashbackCarteiras.FirstAsync(item => item.Id == reserva.CarteiraId, cancellationToken);
        var alocacoes = await _db.CashbackAlocacoes.Where(item => item.ReservaId == reserva.Id).ToListAsync(cancellationToken);
        var agora = DateTime.UtcNow;
        foreach (var grupo in alocacoes.GroupBy(item => item.CreditoId))
        {
            var credito = await _db.CashbackCreditos.FirstAsync(item => item.Id == grupo.Key, cancellationToken);
            var soma = grupo.Sum(item => item.Valor);
            var expirado = credito.Vencido(agora);
            credito.RestaurarConsumo(soma, expirado);
            if (expirado)
            {
                if (!await ExisteChaveAsync($"expira:{credito.Id}", cancellationToken))
                {
                    _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                        carteiraResgate.Id, empresaId, venda.StoreId, venda.Id, credito.Id, reserva.Id,
                        TipoLancamentoCashback.Expiracao, soma, $"expira:{credito.Id}", "lote", null, null, null));
                }
            }
            else
            {
                carteiraResgate.CreditarDisponivel(soma);
            }
        }

        _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
            carteiraResgate.Id, empresaId, venda.StoreId, venda.Id, null, reserva.Id, TipoLancamentoCashback.EstornoResgate,
            reserva.Valor, $"estorno-resgate:{venda.Id}", "lote", null, venda.TerminalId, venda.CancellationReason));
    }

    private async Task ConfirmarPelaVendaAsync(Sale venda, Guid empresaId, CancellationToken cancellationToken)
    {
        var valor = ValorCashback(venda);
        if (valor < 0.01m)
            return;
        if (await ExisteChaveAsync($"resgate:{venda.Id}", cancellationToken) || await ExisteChaveAsync($"resgate-tardio:{venda.Id}", cancellationToken))
            return;

        var reservaId = ReservaDaVenda(venda);
        var reserva = reservaId is Guid id
            ? await _db.CashbackReservas.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            : null;
        if (reserva is { Status: StatusReservaCashback.Confirmada } && reserva.VendaId == venda.Id)
            return;
        if (reserva is { Status: StatusReservaCashback.Reservada } && reserva.ExpiraEm > DateTime.UtcNow && Math.Abs(reserva.Valor - valor) <= 0.009m)
        {
            await ConfirmarReservaAsync(reserva, venda.Id, "lote", venda.TerminalId, cancellationToken);
            return;
        }

        if (venda.ClienteId is not Guid clienteId)
            return;
        var carteira = await _db.CashbackCarteiras.FirstOrDefaultAsync(
            item => item.EmpresaId == empresaId && item.ClienteId == clienteId,
            cancellationToken);
        if (carteira is null)
        {
            await MarcarPendenciaAsync(venda.Id, "carteira ausente", cancellationToken);
            return;
        }

        await AplicarNaCarteiraAsync(carteira, DateTime.UtcNow, cancellationToken);
        var coberto = valor < carteira.Disponivel ? valor : carteira.Disponivel;
        var descoberto = CashbackCalculo.Dinheiro(valor - coberto);
        if (coberto >= 0.01m)
        {
            var restante = await DebitarLivreAsync(carteira, coberto, DateTime.UtcNow, cancellationToken);
            descoberto = CashbackCalculo.Dinheiro(descoberto + restante);
            coberto = CashbackCalculo.Dinheiro(valor - descoberto);
        }

        if (descoberto >= 0.01m)
        {
            carteira.LancarDevedor(descoberto);
            if (!await _db.CashbackDivergencias.AnyAsync(item => item.VendaId == venda.Id, cancellationToken))
            {
                _db.CashbackDivergencias.Add(CashbackDivergencia.Registrar(
                    venda.Id, reserva?.Id, venda.StoreId, valor, coberto, descoberto));
            }
        }

        if (coberto >= 0.01m || descoberto >= 0.01m)
        {
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, empresaId, venda.StoreId, venda.Id, null, reserva?.Id, TipoLancamentoCashback.Resgate, valor,
                $"resgate-tardio:{venda.Id}", "lote", null, venda.TerminalId, descoberto >= 0.01m ? "reserva vencida" : null));
        }
    }

    private async Task ConfirmarReservaAsync(
        CashbackReserva reserva,
        Guid vendaId,
        string origem,
        Guid? terminalId,
        CancellationToken cancellationToken)
    {
        var carteira = await _db.CashbackCarteiras.FirstAsync(item => item.Id == reserva.CarteiraId, cancellationToken);
        var alocacoes = await _db.CashbackAlocacoes.Where(item => item.ReservaId == reserva.Id).ToListAsync(cancellationToken);
        foreach (var alocacao in alocacoes)
        {
            var credito = await _db.CashbackCreditos.FirstAsync(item => item.Id == alocacao.CreditoId, cancellationToken);
            credito.Confirmar(alocacao.Valor);
        }

        carteira.ConfirmarReserva(reserva.Valor);
        reserva.Confirmar(vendaId);
        if (!await ExisteChaveAsync($"resgate:{vendaId}", cancellationToken))
        {
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, reserva.EmpresaId, reserva.LojaId, vendaId, null, reserva.Id, TipoLancamentoCashback.Resgate,
                reserva.Valor, $"resgate:{vendaId}", origem, null, terminalId, null));
        }
    }

    private async Task DevolverReservaAsync(
        CashbackReserva reserva,
        CashbackCarteira carteira,
        StatusReservaCashback destino,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        var alocacoes = await _db.CashbackAlocacoes.Where(item => item.ReservaId == reserva.Id).ToListAsync(cancellationToken);
        foreach (var grupo in alocacoes.GroupBy(item => item.CreditoId))
        {
            var credito = await _db.CashbackCreditos.FirstAsync(item => item.Id == grupo.Key, cancellationToken);
            var soma = grupo.Sum(item => item.Valor);
            credito.Devolver(soma);
            carteira.LiberarReserva(soma);
            if (!credito.Vencido(agora))
                continue;

            var expirado = credito.ExpirarLivre();
            if (expirado <= 0 || await ExisteChaveAsync($"expira:{credito.Id}", cancellationToken))
                continue;
            carteira.ExpirarDisponivel(expirado);
            credito.LiberarAguardo();
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, reserva.EmpresaId, reserva.LojaId, null, credito.Id, reserva.Id,
                TipoLancamentoCashback.Expiracao, expirado, $"expira:{credito.Id}", "rotina", null, null, null));
        }

        if (destino == StatusReservaCashback.Expirada)
            reserva.Expirar();
        else
            reserva.Liberar();

        _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
            carteira.Id, reserva.EmpresaId, reserva.LojaId, null, null, reserva.Id, TipoLancamentoCashback.LiberacaoReserva,
            reserva.Valor, $"libera-reserva:{reserva.Id}", "rotina", null, reserva.TerminalId, null));
    }

    private async Task AplicarNaCarteiraAsync(CashbackCarteira carteira, DateTime agora, CancellationToken cancellationToken)
    {
        var creditos = await _db.CashbackCreditos.Where(item => item.CarteiraId == carteira.Id && item.SaldoLivre > 0).ToListAsync(cancellationToken);
        var promover = creditos.Where(item => item.AguardandoLiberacao && item.Liberado(agora)).ToList();
        foreach (var credito in promover)
        {
            if (await ExisteChaveAsync($"libera:{credito.Id}", cancellationToken))
            {
                credito.LiberarAguardo();
                continue;
            }

            var valor = credito.SaldoLivre;
            credito.LiberarAguardo();
            carteira.Promover(valor);
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, carteira.EmpresaId, credito.LojaId, credito.VendaId, credito.Id, null,
                TipoLancamentoCashback.LiberacaoPendente, valor, $"libera:{credito.Id}", "rotina", null, null, null));
        }

        var vencer = creditos.Where(item => item.Vencido(agora) && item.SaldoLivre > 0).ToList();
        foreach (var credito in vencer)
        {
            if (await ExisteChaveAsync($"expira:{credito.Id}", cancellationToken))
                continue;
            var aguardando = credito.AguardandoLiberacao;
            var valor = credito.ExpirarLivre();
            if (valor <= 0)
                continue;
            if (aguardando)
                carteira.ExpirarPendente(valor);
            else
                carteira.ExpirarDisponivel(valor);
            credito.LiberarAguardo();
            _db.CashbackLancamentos.Add(CashbackLancamento.Registrar(
                carteira.Id, carteira.EmpresaId, credito.LojaId, credito.VendaId, credito.Id, null,
                TipoLancamentoCashback.Expiracao, valor, $"expira:{credito.Id}", "rotina", null, null, null));
        }
    }

    private async Task<decimal> AlocarAsync(
        CashbackCarteira carteira,
        CashbackReserva reserva,
        decimal valor,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        var creditos = await _db.CashbackCreditos
            .Where(item => item.CarteiraId == carteira.Id && item.SaldoLivre > 0 && !item.AguardandoLiberacao)
            .ToListAsync(cancellationToken);
        creditos = creditos
            .Where(item => item.Liberado(agora) && !item.Vencido(agora))
            .OrderBy(item => item.VenceEm)
            .ThenBy(item => item.CriadoEm)
            .ToList();

        var restante = valor;
        foreach (var credito in creditos)
        {
            if (restante <= 0)
                break;
            var tomado = credito.Tomar(restante);
            if (tomado <= 0)
                continue;
            _db.CashbackAlocacoes.Add(CashbackAlocacao.Criar(reserva.Id, credito.Id, tomado));
            restante = CashbackCalculo.Dinheiro(restante - tomado);
        }

        return restante;
    }

    private async Task<decimal> DebitarLivreAsync(
        CashbackCarteira carteira,
        decimal valor,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        var creditos = await _db.CashbackCreditos
            .Where(item => item.CarteiraId == carteira.Id && item.SaldoLivre > 0 && !item.AguardandoLiberacao)
            .ToListAsync(cancellationToken);
        creditos = creditos
            .Where(item => !item.Vencido(agora))
            .OrderBy(item => item.VenceEm)
            .ThenBy(item => item.CriadoEm)
            .ToList();
        var restante = valor;
        foreach (var credito in creditos)
        {
            if (restante <= 0)
                break;
            var tomado = credito.Tomar(restante);
            credito.Confirmar(tomado);
            restante -= tomado;
        }

        var coberto = valor - restante;
        if (coberto > 0)
            carteira.ConsumirDisponivel(coberto);
        return restante < 0 ? 0 : restante;
    }

    private async Task<CashbackCarteira> TravarCarteiraAsync(Guid id, CancellationToken cancellationToken)
    {
        var sqlite = _db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
        if (sqlite)
            return await _db.CashbackCarteiras.FirstAsync(item => item.Id == id, cancellationToken);

        var travada = await _db.CashbackCarteiras
            .FromSqlInterpolated($"SELECT * FROM CashbackCarteiras WHERE Id = {id} FOR UPDATE")
            .AsTracking()
            .FirstAsync(cancellationToken);
        return travada;
    }

    private async Task<CashbackCarteira> ObterOuAbrirCarteiraAsync(Guid empresaId, Guid clienteId, CancellationToken cancellationToken)
    {
        var carteira = await _db.CashbackCarteiras.FirstOrDefaultAsync(
            item => item.EmpresaId == empresaId && item.ClienteId == clienteId,
            cancellationToken);
        if (carteira is not null)
            return carteira;

        carteira = CashbackCarteira.Abrir(empresaId, clienteId);
        _db.CashbackCarteiras.Add(carteira);
        return carteira;
    }

    private async Task<(CashbackPrograma? Programa, CashbackRegra? Regra)> ProgramaERegraAsync(
        Guid empresaId,
        DateTime instante,
        CancellationToken cancellationToken)
    {
        var programa = await _db.CashbackProgramas.FirstOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        if (programa is null)
            return (null, null);
        var regras = await _db.CashbackRegras.Where(item => item.ProgramaId == programa.Id).ToListAsync(cancellationToken);
        var regra = regras.Where(item => item.Cobre(instante)).OrderByDescending(item => item.VigenciaInicio).FirstOrDefault();
        return (programa, regra);
    }

    private async Task<CashbackRegra?> RegraAtualAsync(Guid programaId, CancellationToken cancellationToken)
    {
        var regras = await _db.CashbackRegras.Where(item => item.ProgramaId == programaId).ToListAsync(cancellationToken);
        return regras.Where(item => item.Ativa).OrderByDescending(item => item.VigenciaInicio).FirstOrDefault()
            ?? regras.OrderByDescending(item => item.VigenciaInicio).FirstOrDefault();
    }

    private async Task ExigirClienteAsync(Guid empresaId, Guid clienteId, CancellationToken cancellationToken)
    {
        var cliente = await _db.Clientes.FirstOrDefaultAsync(item => item.Id == clienteId, cancellationToken)
            ?? throw new RecusaApiException("Cliente não encontrado.");
        if (_db.Entry(cliente).Property<Guid>("EmpresaId").CurrentValue != empresaId)
            throw new RecusaApiException("Cliente fora da empresa.");
    }

    private async Task<bool> ExisteChaveAsync(string chave, CancellationToken cancellationToken)
        => await _db.CashbackLancamentos.AnyAsync(item => item.ChaveIdempotencia == chave, cancellationToken);

    private async Task MarcarPendenciaAsync(Guid vendaId, string motivo, CancellationToken cancellationToken)
    {
        var atual = await _db.CashbackPendencias.FirstOrDefaultAsync(item => item.VendaId == vendaId, cancellationToken);
        if (atual is null)
            _db.CashbackPendencias.Add(CashbackPendencia.Abrir(vendaId, motivo));
        else if (atual.ResolvidaEm is null)
            atual.RegistrarTentativa(motivo);
        else
            atual.Reabrir(motivo);
    }

    private async Task ResolverPendenciaAsync(Guid vendaId, CancellationToken cancellationToken)
    {
        var atual = await _db.CashbackPendencias.FirstOrDefaultAsync(item => item.VendaId == vendaId && item.ResolvidaEm == null, cancellationToken);
        atual?.Resolver();
    }

    private async Task<CarteiraCashbackResposta> MontarCarteiraAsync(CashbackCarteira carteira, CancellationToken cancellationToken)
    {
        var cliente = await _db.Clientes.FirstAsync(item => item.Id == carteira.ClienteId, cancellationToken);
        var limite = DateTime.UtcNow.AddDays(7);
        var creditos = await _db.CashbackCreditos.Where(item => item.CarteiraId == carteira.Id && item.SaldoLivre > 0).ToListAsync(cancellationToken);
        var proximos = creditos
            .Where(item => !item.AguardandoLiberacao && item.VenceEm <= limite)
            .OrderBy(item => item.VenceEm)
            .Select(item => new CreditoProximoResposta(item.Id, item.SaldoLivre, item.VenceEm))
            .ToList();
        return new CarteiraCashbackResposta(
            carteira.ClienteId,
            cliente.Nome,
            Mascarar(cliente.Documento),
            carteira.Pendente,
            carteira.Disponivel,
            carteira.Reservado,
            carteira.Devedor,
            DateTime.UtcNow,
            proximos);
    }

    private static bool PodeResgatar(CashbackPrograma programa)
        => programa.Ativo || !programa.BloquearResgate;

    private static decimal ValorCashback(Sale venda)
    {
        if (venda.CashbackValor > 0)
            return venda.CashbackValor;
        return venda.Payments
            .Where(item => item.FormaPagamentoId == FormaPagamento.IdCashback && item.Status != PaymentStatus.Cancelled)
            .Sum(item => item.Amount);
    }

    private static Guid? ReservaDaVenda(Sale venda)
    {
        if (venda.CashbackReservaId is Guid reserva)
            return reserva;
        foreach (var pagamento in venda.Payments)
        {
            if (pagamento.FormaPagamentoId == FormaPagamento.IdCashback && Guid.TryParse(pagamento.ExternalReference, out var id))
                return id;
        }

        return null;
    }

    private static ProgramaCashbackResposta ParaResposta(CashbackPrograma programa, CashbackRegra? regra)
        => new(
            programa.Ativo,
            programa.BloquearResgate,
            programa.TratamentoFiscal,
            programa.Nome,
            programa.Descricao,
            regra?.Percentual ?? 0,
            regra?.ValorMinimoCompra ?? 0,
            regra?.TetoPorVenda,
            regra?.DiasLiberacao ?? 0,
            regra?.DiasValidade ?? 0,
            regra?.PercentualMaximoResgate ?? 0,
            regra?.ValorMinimoResgate ?? 0);

    private static ReservaCashbackResposta ParaReserva(CashbackReserva reserva)
        => new(reserva.Id, reserva.Valor, reserva.TratamentoFiscal, reserva.ExpiraEm, reserva.Status);

    private static string? Mascarar(string? documento)
    {
        if (string.IsNullOrWhiteSpace(documento))
            return null;
        var digitos = new string(documento.Where(char.IsDigit).ToArray());
        return digitos.Length < 2 ? "***" : $"***{digitos[^2..]}";
    }

    private static bool Diferente(decimal esquerda, decimal direita)
        => Math.Abs(esquerda - direita) > 0.009m;
}
