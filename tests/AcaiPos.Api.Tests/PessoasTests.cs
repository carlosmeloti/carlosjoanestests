using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class PessoasTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public PessoasTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Ultima_Gravacao_Vence_E_Desde_Traz_So_O_Recente()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-PES", "PDV-PES");
        var pessoaId = Guid.NewGuid();
        var antigaId = Guid.NewGuid();
        var antigo = DateTime.UtcNow.AddHours(-3);
        var meio = DateTime.UtcNow.AddHours(-2);
        var recente = DateTime.UtcNow.AddHours(-1);

        Autenticar(client, acesso.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = pessoaId,
            Nome = "Ana",
            Documento = "123.456.789-09",
            Telefone = "(11) 98888-7777",
            UpdatedAt = antigo
        })).StatusCode);

        using var admin = new HttpRequestMessage(HttpMethod.Post, "/api/clientes")
        {
            Content = JsonContent.Create(new
            {
                Id = pessoaId,
                LojaId = acesso.LojaId,
                Nome = "Bia",
                Documento = "12345678909",
                UpdatedAt = recente
            })
        };
        admin.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var adminResposta = await client.SendAsync(admin);
        Assert.Equal(HttpStatusCode.OK, adminResposta.StatusCode);
        var vencedora = await adminResposta.Content.ReadFromJsonAsync<PessoaPedido>();
        Assert.Equal("Bia", vencedora!.Nome);
        Assert.Equal("12345678909", vencedora.Documento);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = pessoaId,
            Nome = "Carla",
            UpdatedAt = meio
        })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = antigaId,
            Nome = "Antiga",
            UpdatedAt = antigo
        })).StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var gravada = await db.Clientes.SingleAsync(item => item.Id == pessoaId);
            Assert.Equal("Bia", gravada.Nome);
        }

        var recebido = await client.GetFromJsonAsync<PessoasRemotas>(
            "/api/clientes?desde=" + Uri.EscapeDataString(meio.ToString("o")));
        Assert.NotNull(recebido);
        var descida = Assert.Single(recebido.Pessoas);
        Assert.Equal(pessoaId, descida.Id);
        Assert.Equal("Bia", descida.Nome);
    }

    [Fact]
    public async Task Venda_Sobe_Com_Comprador_Com_Atendente_E_Sem_Nenhum()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-VEN", "PDV-VEN");
        Autenticar(client, acesso.Token);
        var compradorId = Guid.NewGuid();
        var atendenteId = Guid.NewGuid();
        var operadorId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = compradorId,
            Nome = "Cliente da venda",
            UpdatedAt = DateTime.UtcNow
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/vendedores", new
        {
            Id = atendenteId,
            Nome = "Atendente da venda",
            UpdatedAt = DateTime.UtcNow
        })).StatusCode);

        var comOsDois = Guid.NewGuid();
        var soComprador = Guid.NewGuid();
        var semNinguem = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(acesso, comOsDois, operadorId, compradorId, "Cliente da venda", atendenteId, "Atendente da venda"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(acesso, soComprador, operadorId, compradorId, "Cliente da venda", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(acesso, semNinguem, operadorId, null, null, null, null))).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var completa = await db.Sales.SingleAsync(item => item.Id == comOsDois);
        Assert.Equal(compradorId, completa.ClienteId);
        Assert.Equal("Cliente da venda", completa.ClienteNome);
        Assert.Equal(atendenteId, completa.VendedorId);
        Assert.Equal("Atendente da venda", completa.VendedorNome);
        Assert.NotEqual(completa.ClienteId, completa.VendedorId);

        var parcial = await db.Sales.SingleAsync(item => item.Id == soComprador);
        Assert.Equal(compradorId, parcial.ClienteId);
        Assert.Null(parcial.VendedorId);

        var vazia = await db.Sales.SingleAsync(item => item.Id == semNinguem);
        Assert.Null(vazia.ClienteId);
        Assert.Null(vazia.VendedorId);
    }

    private static object Lote(
        Acesso acesso,
        Guid vendaId,
        Guid operadorId,
        Guid? clienteId,
        string? clienteNome,
        Guid? vendedorId,
        string? vendedorNome)
        => new
        {
            Vendas = new[]
            {
                new
                {
                    Id = vendaId,
                    CashRegisterId = Guid.NewGuid(),
                    TerminalId = acesso.TerminalId,
                    StoreId = acesso.LojaId,
                    OperatorId = operadorId,
                    Status = "Completed",
                    Origin = "Pos",
                    TicketNumber = $"T-{vendaId:N}"[..12],
                    Subtotal = 10m,
                    Total = 10m,
                    ClienteId = clienteId,
                    ClienteNome = clienteNome,
                    VendedorId = vendedorId,
                    VendedorNome = vendedorNome,
                    Itens = new[]
                    {
                        new
                        {
                            Id = Guid.NewGuid(),
                            ProductId = Guid.NewGuid(),
                            ProductName = "Açaí",
                            ProductSku = "ACAI",
                            Quantity = 1m,
                            UnitPrice = 10m,
                            Subtotal = 10m
                        }
                    },
                    Pagamentos = Array.Empty<object>()
                }
            }
        };

    private async Task<Acesso> InscreverAsync(HttpClient client, string loja, string terminal)
    {
        using var inscricao = new HttpRequestMessage(HttpMethod.Post, "/api/inscricoes")
        {
            Content = JsonContent.Create(new InscricaoRequest(loja, loja, terminal, terminal))
        };
        inscricao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(inscricao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<InscricaoResponse>();
        Assert.NotNull(criada);
        var tokenResposta = await client.PostAsJsonAsync("/api/tokens", new TokenRequest(criada.TerminalId, criada.Segredo));
        var token = await tokenResposta.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        return new Acesso(criada.LojaId, criada.TerminalId, token.AccessToken);
    }

    private static void Autenticar(HttpClient client, string token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private sealed record Acesso(Guid LojaId, Guid TerminalId, string Token);
}
