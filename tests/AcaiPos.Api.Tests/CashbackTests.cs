using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Services;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AcaiPos.Api.Tests;

public class CashbackTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void Worker_nao_sobe_em_teste()
    {
        Assert.DoesNotContain(
            _factory.Services.GetServices<IHostedService>(),
            servico => servico.GetType().Name == nameof(CashbackExpiracao));
    }

    [Fact]
    public async Task Lote_concede_uma_vez_e_cliente_ausente_nao_recusa_a_venda()
    {
        var cenario = await Cenario.Abrir(_factory);
        var venda = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(venda, 100, cenario.ClienteId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(venda, 100, cenario.ClienteId)).StatusCode);
        var carteira = await cenario.Carteira();
        Assert.Equal(10, carteira.Disponivel);

        var semCliente = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(semCliente, 100, null)).StatusCode);
        Assert.Equal(10, (await cenario.Carteira()).Disponivel);

        var futuro = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(futuro, 100, futuro)).StatusCode);
        await cenario.CriarCliente(futuro, "Cliente tardio");
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(futuro, 100, futuro, nome: "Cliente tardio")).StatusCode);
        Assert.Equal(10, (await cenario.Carteira(futuro)).Disponivel);
    }

    [Fact]
    public async Task Credito_pendente_nao_resgata_e_vencido_expira_uma_vez()
    {
        var cenario = await Cenario.Abrir(_factory, diasLiberacao: 2, diasValidade: 1);
        var pendente = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(pendente, 100, cenario.ClienteId)).StatusCode);
        var carteira = await cenario.Carteira();
        Assert.Equal(10, carteira.Pendente);
        Assert.Equal(0, carteira.Disponivel);
        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Reservar(4, 100)).StatusCode);

        await cenario.SalvarPrograma();
        var vencida = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(vencida, 100, cenario.ClienteId)).StatusCode);
        await cenario.EnvelhecerCredito(vencida);
        Assert.Equal(0, (await cenario.Carteira()).Disponivel);
        Assert.Equal(1, (await cenario.Extrato()).Lancamentos.Count(item => item.Tipo == TipoLancamentoCashback.Expiracao));
        await cenario.Carteira();
        Assert.Equal(1, (await cenario.Extrato()).Lancamentos.Count(item => item.Tipo == TipoLancamentoCashback.Expiracao));
    }

    [Fact]
    public async Task Resgate_parcial_recusa_excesso_e_duas_reservas_concorrentes()
    {
        var cenario = await Cenario.Abrir(_factory);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        var parcial = await cenario.Reservar(4, 100);
        Assert.Equal(HttpStatusCode.OK, parcial.StatusCode);
        var reserva = await parcial.Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(reserva);
        Assert.Equal(HttpStatusCode.OK, (await cenario.Confirmar(reserva.Id, Guid.NewGuid())).StatusCode);
        Assert.Equal(6, (await cenario.Carteira()).Disponivel);

        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Reservar(20, 100)).StatusCode);
        await cenario.SalvarPrograma(percentualMaximoResgate: 50);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Reservar(8, 10)).StatusCode);

        var saldo = (await cenario.Carteira()).Disponivel;
        var uma = cenario.Reservar(saldo, 1000);
        var outra = cenario.Reservar(saldo, 1000);
        var respostas = await Task.WhenAll(uma, outra);
        Assert.Equal(1, respostas.Count(item => item.StatusCode == HttpStatusCode.OK));
        Assert.Equal(0, (await cenario.Carteira()).Disponivel);
    }

    [Fact]
    public async Task Reserva_abandonada_volta_e_lote_atrasado_gera_devedor()
    {
        var cenario = await Cenario.Abrir(_factory);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        var resposta = await cenario.Reservar(10, 100);
        var reserva = await resposta.Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(reserva);
        await cenario.ExpirarReserva(reserva.Id);
        await cenario.Vencer();
        Assert.Equal(10, (await cenario.Carteira()).Disponivel);

        var segunda = await cenario.Reservar(10, 100);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        var venda = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(
            venda, 10, cenario.ClienteId, cashback: 10, reservaId: reserva.Id, tratamento: TratamentoFiscalCashback.Pagamento, total: 10)).StatusCode);
        var carteira = await cenario.Carteira();
        Assert.Equal(0, carteira.Disponivel);
        Assert.Equal(10, carteira.Devedor);
    }

    [Fact]
    public async Task Cancelamento_estorna_restaura_e_gasto_vira_devedor()
    {
        var cenario = await Cenario.Abrir(_factory);
        var origem = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(origem, 100, cenario.ClienteId)).StatusCode);
        var reserva = await (await cenario.Reservar(10, 100)).Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(reserva);
        var uso = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(
            uso, 100, null, cashback: 10, reservaId: reserva.Id, tratamento: TratamentoFiscalCashback.Pagamento)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(uso, 100, null, status: SaleStatus.Cancelled)).StatusCode);
        Assert.Equal(10, (await cenario.Carteira()).Disponivel);

        var deNovo = await (await cenario.Reservar(10, 100)).Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(deNovo);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(
            Guid.NewGuid(), 100, null, cashback: 10, reservaId: deNovo.Id, tratamento: TratamentoFiscalCashback.Pagamento)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(origem, 100, cenario.ClienteId, status: SaleStatus.Cancelled)).StatusCode);
        var depois = await cenario.Carteira();
        Assert.Equal(0, depois.Disponivel);
        Assert.Equal(10, depois.Devedor);

        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 40, cenario.ClienteId)).StatusCode);
        var quitada = await cenario.Carteira();
        Assert.Equal(6, quitada.Devedor);
        Assert.Equal(0, quitada.Disponivel);
    }

    [Fact]
    public async Task Programa_desligado_ajuste_e_outra_empresa()
    {
        var cenario = await Cenario.Abrir(_factory);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        await cenario.SalvarPrograma(ativo: false);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        Assert.Equal(10, (await cenario.Carteira()).Disponivel);
        Assert.Equal(HttpStatusCode.OK, (await cenario.Reservar(4, 100)).StatusCode);
        await cenario.SalvarPrograma(ativo: false, bloquearResgate: true);
        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Reservar(1, 100)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Ajustar(1, "curto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cenario.AjustarPeloTerminal(1, "ajuste autorizado pelo administrador")).StatusCode);

        var fora = await cenario.ClienteDeOutraEmpresa();
        Assert.Equal(HttpStatusCode.BadRequest, (await cenario.Terminal.GetAsync("/api/cashback/carteiras/" + fora)).StatusCode);
        var conciliacao = await cenario.Pessoa.GetAsync("/api/cashback/conciliacao");
        Assert.Equal(HttpStatusCode.OK, conciliacao.StatusCode);
    }

    [Fact]
    public async Task Cada_modo_fiscal_fica_fotografado_na_venda()
    {
        var cenario = await Cenario.Abrir(_factory);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
        var pagamento = await (await cenario.Reservar(10, 100)).Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(pagamento);
        Assert.Equal(TratamentoFiscalCashback.Pagamento, pagamento.TratamentoFiscal);
        var vendaPagamento = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(
            vendaPagamento, 100, cenario.ClienteId, cashback: 10, reservaId: pagamento.Id, tratamento: TratamentoFiscalCashback.Pagamento, total: 100)).StatusCode);

        await cenario.SalvarPrograma(tratamento: TratamentoFiscalCashback.Desconto);
        var gravada = await cenario.LerReserva(pagamento.Id);
        Assert.Equal(TratamentoFiscalCashback.Pagamento, gravada.TratamentoFiscal);
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);

        var desconto = await (await cenario.Reservar(10, 100)).Content.ReadFromJsonAsync<ReservaCashbackResposta>(Json);
        Assert.NotNull(desconto);
        Assert.Equal(TratamentoFiscalCashback.Desconto, desconto.TratamentoFiscal);
        var vendaDesconto = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(
            vendaDesconto, 100, cenario.ClienteId, cashback: 10, reservaId: desconto.Id, tratamento: TratamentoFiscalCashback.Desconto, total: 90)).StatusCode);
        var venda = await cenario.LerVenda(vendaDesconto);
        Assert.Equal(90, venda.Total);
        Assert.Equal(0, venda.DiscountAmount);
        Assert.Equal(10, venda.CashbackValor);
        Assert.Equal(TratamentoFiscalCashback.Desconto, venda.CashbackTratamento);
    }

    [Fact]
    public async Task Falha_interna_de_cashback_nao_escapa_e_o_lote_segue()
    {
        var cenario = await Cenario.Abrir(_factory);
        await using var escopo = _factory.Services.CreateAsyncScope();
        var servico = escopo.ServiceProvider.GetRequiredService<CashbackServico>();
        var categoria = Category.Create("Bowls");
        var produto = Product.Create("Açaí", "ACAI", [categoria.Id], 10m);
        var venda = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "T-FALHA");
        venda.AddItem(produto, 1);
        venda.AddPayment(FormaPagamento.IdPix, "PIX", false, 10);
        venda.Complete();
        typeof(Sale).GetProperty(nameof(Sale.StoreId))!.SetValue(venda, Guid.NewGuid());
        await servico.ConciliarVendaAsync(venda, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, (await cenario.EnviarVenda(Guid.NewGuid(), 100, cenario.ClienteId)).StatusCode);
    }

    private sealed class Cenario
    {
        public HttpClient Terminal { get; }
        public HttpClient Pessoa { get; }
        public Guid LojaId { get; }
        public Guid TerminalId { get; }
        public Guid ClienteId { get; }
        private readonly ApiFactory _factory;

        private Cenario(ApiFactory factory, HttpClient terminal, HttpClient pessoa, Guid lojaId, Guid terminalId, Guid clienteId)
        {
            _factory = factory;
            Terminal = terminal;
            Pessoa = pessoa;
            LojaId = lojaId;
            TerminalId = terminalId;
            ClienteId = clienteId;
        }

        public static async Task<Cenario> Abrir(
            ApiFactory factory,
            int diasLiberacao = 0,
            int diasValidade = 90,
            decimal percentual = 10)
        {
            var terminal = factory.CreateClient();
            var inscricao = await Enviar<InscricaoResponse>(terminal, HttpMethod.Post, "/api/inscricoes",
                new InscricaoRequest("LOJA-CB", "Loja Cashback", "PDV-CB", "Caixa"), admin: true);
            var token = await Enviar<TokenResponse>(terminal, HttpMethod.Post, "/api/tokens", new TokenRequest(inscricao.TerminalId, inscricao.Segredo));
            terminal.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

            await Enviar<UsuarioGestaoItem>(terminal, HttpMethod.Post, "/api/usuarios/inicial",
                new UsuarioInicialRequest(inscricao.LojaId, "Admin", "admin", "senha-admin", "1234"), admin: true);
            var pessoa = factory.CreateClient();
            var sessao = await Enviar<SessaoResponse>(pessoa, HttpMethod.Post, "/api/sessoes", new SessaoPedido("admin", "senha-admin"));
            pessoa.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.AccessToken);

            var clienteId = Guid.NewGuid();
            var cenario = new Cenario(factory, terminal, pessoa, inscricao.LojaId, inscricao.TerminalId, clienteId);
            await cenario.CriarCliente(clienteId, "Ana");
            await cenario.SalvarPrograma(diasLiberacao: diasLiberacao, diasValidade: diasValidade, percentual: percentual);
            return cenario;
        }

        public Task<HttpResponseMessage> EnviarVenda(
            Guid vendaId,
            decimal subtotal,
            Guid? clienteId,
            string? nome = "Ana",
            DateTime? soldAt = null,
            decimal cashback = 0,
            Guid? reservaId = null,
            TratamentoFiscalCashback? tratamento = null,
            decimal? total = null,
            SaleStatus status = SaleStatus.Completed)
        {
            var valor = total ?? subtotal - (tratamento == TratamentoFiscalCashback.Desconto ? cashback : 0);
            var pagamentos = new List<PagamentoLote>();
            if (cashback > 0 && tratamento == TratamentoFiscalCashback.Pagamento)
            {
                pagamentos.Add(new PagamentoLote
                {
                    Id = Guid.NewGuid(),
                    FormaPagamentoId = FormaPagamento.IdCashback,
                    Descricao = "Cashback",
                    Amount = cashback,
                    ExternalReference = reservaId?.ToString(),
                    Status = PaymentStatus.Confirmed
                });
            }

            var restante = valor - pagamentos.Sum(item => item.Amount);
            if (restante > 0)
            {
                pagamentos.Add(new PagamentoLote
                {
                    Id = Guid.NewGuid(),
                    FormaPagamentoId = FormaPagamento.IdPix,
                    Descricao = "PIX",
                    Amount = restante,
                    Status = PaymentStatus.Confirmed
                });
            }

            var lote = new LoteRequest
            {
                Vendas =
                [
                    new VendaLote
                    {
                        Id = vendaId,
                        CashRegisterId = Guid.NewGuid(),
                        TerminalId = TerminalId,
                        StoreId = LojaId,
                        OperatorId = Guid.NewGuid(),
                        SoldAt = soldAt ?? DateTime.UtcNow,
                        Subtotal = subtotal,
                        Total = valor,
                        Status = status,
                        Origin = SaleOrigin.Pos,
                        CancellationReason = status == SaleStatus.Cancelled ? "Cliente desistiu da compra" : null,
                        CancelledAt = status == SaleStatus.Cancelled ? DateTime.UtcNow : null,
                        TicketNumber = vendaId.ToString("N")[..12],
                        ClienteId = clienteId,
                        ClienteNome = clienteId is null ? null : nome,
                        CashbackValor = tratamento == TratamentoFiscalCashback.Desconto ? cashback : 0,
                        CashbackReservaId = tratamento == TratamentoFiscalCashback.Desconto ? reservaId : null,
                        CashbackTratamento = tratamento,
                        Itens =
                        [
                            new ItemLote
                            {
                                Id = Guid.NewGuid(),
                                ProductId = Guid.NewGuid(),
                                ProductName = "Açaí",
                                ProductSku = "ACAI",
                                Quantity = 1,
                                UnitPrice = subtotal,
                                Subtotal = subtotal
                            }
                        ],
                        Pagamentos = pagamentos
                    }
                ]
            };
            return Terminal.PostAsJsonAsync("/api/lotes", lote, Json);
        }

        public async Task CriarCliente(Guid id, string nome)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/clientes")
            {
                Content = JsonContent.Create(new PessoaPedido { Id = id, LojaId = LojaId, Nome = nome }, options: Json)
            };
            pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
            var resposta = await Terminal.SendAsync(pedido);
            await Garantir(resposta);
        }

        public async Task SalvarPrograma(
            bool ativo = true,
            bool bloquearResgate = false,
            int diasLiberacao = 0,
            int diasValidade = 90,
            decimal percentual = 10,
            decimal percentualMaximoResgate = 100,
            TratamentoFiscalCashback tratamento = TratamentoFiscalCashback.Pagamento)
        {
            var resposta = await Pessoa.PutAsJsonAsync("/api/cashback/programa", new ProgramaCashbackPedido
            {
                Nome = "Cashback",
                Ativo = ativo,
                BloquearResgate = bloquearResgate,
                TratamentoFiscal = tratamento,
                Percentual = percentual,
                DiasLiberacao = diasLiberacao,
                DiasValidade = diasValidade,
                PercentualMaximoResgate = percentualMaximoResgate,
                NomeRegra = "Padrão"
            }, Json);
            await Garantir(resposta);
        }

        public Task<HttpResponseMessage> Reservar(decimal valor, decimal subtotal)
            => Terminal.PostAsJsonAsync("/api/cashback/resgates", new ReservaCashbackPedido
            {
                Chave = Guid.NewGuid().ToString("N"),
                ClienteId = ClienteId,
                Valor = valor,
                Subtotal = subtotal
            }, Json);

        public Task<HttpResponseMessage> Confirmar(Guid reservaId, Guid vendaId)
            => Terminal.PostAsJsonAsync($"/api/cashback/resgates/{reservaId}/confirmar", new ConfirmacaoCashbackPedido { VendaId = vendaId }, Json);

        public async Task<CarteiraCashbackResposta> Carteira(Guid? clienteId = null)
        {
            var resposta = await Terminal.GetAsync("/api/cashback/carteiras/" + (clienteId ?? ClienteId));
            await Garantir(resposta);
            return (await resposta.Content.ReadFromJsonAsync<CarteiraCashbackResposta>(Json))!;
        }

        public async Task<ExtratoCashbackResposta> Extrato()
        {
            var resposta = await Terminal.GetAsync($"/api/cashback/carteiras/{ClienteId}/extrato");
            await Garantir(resposta);
            return (await resposta.Content.ReadFromJsonAsync<ExtratoCashbackResposta>(Json))!;
        }

        public Task<HttpResponseMessage> Ajustar(decimal valor, string motivo)
            => Pessoa.PostAsJsonAsync("/api/cashback/ajustes", new AjusteCashbackPedido
            {
                ClienteId = ClienteId,
                Valor = valor,
                Motivo = motivo
            }, Json);

        public async Task ExpirarReserva(Guid reservaId)
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<CentralDbContext>();
            var reserva = await db.CashbackReservas.FirstAsync(item => item.Id == reservaId);
            typeof(CashbackReserva).GetProperty(nameof(CashbackReserva.ExpiraEm))!.SetValue(reserva, DateTime.UtcNow.AddMinutes(-1));
            await db.SaveChangesAsync();
        }

        public async Task Vencer()
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var servico = escopo.ServiceProvider.GetRequiredService<CashbackServico>();
            await servico.AplicarVencimentosAsync(CancellationToken.None);
        }

        public async Task EnvelhecerCredito(Guid vendaId)
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<CentralDbContext>();
            var credito = await db.CashbackCreditos.FirstAsync(item => item.VendaId == vendaId);
            var passado = DateTime.UtcNow.AddMinutes(-1);
            typeof(CashbackCredito).GetProperty(nameof(CashbackCredito.LiberarEm))!.SetValue(credito, passado);
            typeof(CashbackCredito).GetProperty(nameof(CashbackCredito.VenceEm))!.SetValue(credito, passado);
            credito.LiberarAguardo();
            await db.SaveChangesAsync();
        }

        public Task<HttpResponseMessage> AjustarPeloTerminal(decimal valor, string motivo)
            => Terminal.PostAsJsonAsync("/api/cashback/ajustes", new AjusteCashbackPedido
            {
                ClienteId = ClienteId,
                Valor = valor,
                Motivo = motivo
            }, Json);

        public async Task<CashbackReserva> LerReserva(Guid id)
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<CentralDbContext>();
            return await db.CashbackReservas.AsNoTracking().FirstAsync(item => item.Id == id);
        }

        public async Task<Sale> LerVenda(Guid id)
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<CentralDbContext>();
            return await db.Sales.AsNoTracking().FirstAsync(item => item.Id == id);
        }

        public async Task<Guid> ClienteDeOutraEmpresa()
        {
            await using var escopo = _factory.Services.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<CentralDbContext>();
            var empresa = Empresa.Criar("Outra");
            var cliente = Cliente.Criar("Fora", "12345678901", null, null, null);
            db.Empresas.Add(empresa);
            db.Clientes.Add(cliente);
            db.Entry(cliente).Property("EmpresaId").CurrentValue = empresa.Id;
            await db.SaveChangesAsync();
            return cliente.Id;
        }

        private static async Task<T> Enviar<T>(HttpClient client, HttpMethod metodo, string caminho, object corpo, bool admin = false)
        {
            using var pedido = new HttpRequestMessage(metodo, caminho)
            {
                Content = JsonContent.Create(corpo, options: Json)
            };
            if (admin)
                pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
            var resposta = await client.SendAsync(pedido);
            await Garantir(resposta);
            return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
        }

        private static async Task Garantir(HttpResponseMessage resposta)
        {
            if (resposta.IsSuccessStatusCode)
                return;
            var corpo = await resposta.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"{(int)resposta.StatusCode} {resposta.RequestMessage?.RequestUri}: {corpo}");
        }
    }
}
