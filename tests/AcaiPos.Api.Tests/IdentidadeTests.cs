using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class IdentidadeTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Bootstrap_Sessao_Descida_E_Lote_Respeitam_A_Loja()
    {
        var client = _factory.CreateClient();
        var lojaA = await InscreverAsync(client, "LOJA-ID-A", "PDV-ID-A");
        var lojaB = await InscreverAsync(client, "LOJA-ID-B", "PDV-ID-B");

        var adminA = await BootstrapAsync(client, lojaA.LojaId, "admin-a", "senha-admin");
        var repetido = await EnviarInicialAsync(client, lojaA.LojaId, "outro", "senha-admin");
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        var segundaLoja = await EnviarInicialAsync(client, lojaB.LojaId, "admin-b", "senha-admin");
        Assert.Equal(HttpStatusCode.Conflict, segundaLoja.StatusCode);

        var sessao = await EntrarAsync(client, "admin-a", "senha-admin");
        Assert.Equal(lojaA.LojaId, sessao.LojaId);
        Assert.Contains("usuarios.gerir", sessao.Permissoes);
        Assert.DoesNotContain("pinHash", JsonSerializer.Serialize(sessao), StringComparison.OrdinalIgnoreCase);

        Autenticar(client, sessao.AccessToken);
        var criacao = await client.PostAsJsonAsync("/api/usuarios", new UsuarioPedido
        {
            Nome = "Operador",
            Username = "operador-a",
            Papel = UserRole.Operator,
            Pin = "1234",
            Senha = "senha-operador",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, criacao.StatusCode);

        var gerente = await client.PostAsJsonAsync("/api/usuarios", new UsuarioPedido
        {
            Nome = "Gerente",
            Username = "gerente-a",
            Papel = UserRole.Manager,
            Pin = "1234",
            Senha = "senha-gerente",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, gerente.StatusCode);

        var listaPessoa = await client.GetAsync("/api/usuarios");
        var jsonPessoa = await listaPessoa.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, listaPessoa.StatusCode);
        Assert.DoesNotContain("pinHash", jsonPessoa, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha-admin", jsonPessoa, StringComparison.Ordinal);
        Assert.Contains("operador-a", jsonPessoa, StringComparison.Ordinal);

        Autenticar(client, (await EntrarAsync(client, "gerente-a", "senha-gerente")).AccessToken);
        var negado = await client.GetAsync("/api/usuarios");
        Assert.Equal(HttpStatusCode.Forbidden, negado.StatusCode);

        var operador = await EntrarSemTokenAsync(client, "operador-a", "senha-operador");
        Assert.Equal(HttpStatusCode.Unauthorized, operador.StatusCode);

        Autenticar(client, lojaA.Token);
        var descida = await client.GetAsync("/api/usuarios");
        var jsonDescida = await descida.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, descida.StatusCode);
        Assert.Contains("pbkdf2$", jsonDescida, StringComparison.Ordinal);
        Assert.Contains(adminA.Id.ToString(), jsonDescida, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senhaHash", jsonDescida, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha-admin", jsonDescida, StringComparison.Ordinal);
        Assert.DoesNotContain("admin-b", jsonDescida, StringComparison.Ordinal);

        Autenticar(client, lojaB.Token);
        var descidaB = await client.GetAsync("/api/usuarios");
        Assert.Contains(adminA.Id.ToString(), await descidaB.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        Guid fora;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var usuario = User.Create("Fora", "fora-loja", "hash", UserRole.Operator);
            db.Users.Add(usuario);
            db.VinculosLoja.Add(VinculoLoja.Criar(usuario.Id, Guid.NewGuid(), UserRole.Operator));
            await db.SaveChangesAsync();
            fora = usuario.Id;
        }

        Autenticar(client, lojaA.Token);
        var recusaResposta = await client.PostAsJsonAsync("/api/lotes", Lote(lojaA, fora));
        Assert.Equal(HttpStatusCode.BadRequest, recusaResposta.StatusCode);
        Assert.Contains("Operador de outra loja.", await recusaResposta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(lojaA, Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(lojaA, adminA.Id))).StatusCode);
        Autenticar(client, lojaB.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Lote(lojaB, adminA.Id))).StatusCode);
    }

    [Fact]
    public async Task Cinco_Falhas_Bloqueiam_A_Sessao_Ate_O_Prazo()
    {
        var client = _factory.CreateClient();
        var loja = await InscreverAsync(client, "LOJA-BLOQ", "PDV-BLOQ");
        await BootstrapAsync(client, loja.LojaId, "admin-bloq", "senha-admin");

        for (var tentativa = 1; tentativa <= 4; tentativa++)
        {
            var resposta = await EntrarSemTokenAsync(client, "admin-bloq", "errada");
            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            Assert.DoesNotContain("bloqueado", await resposta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }

        var quinta = await EntrarSemTokenAsync(client, "admin-bloq", "errada");
        Assert.Contains("bloqueado", await quinta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var ainda = await EntrarSemTokenAsync(client, "admin-bloq", "senha-admin");
        Assert.Equal(HttpStatusCode.Unauthorized, ainda.StatusCode);
        Assert.Contains("bloqueado", await ainda.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var usuario = await db.Users.SingleAsync(item => item.Username == "admin-bloq");
            db.Entry(usuario).Property("BloqueadoAte").CurrentValue = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var liberado = await EntrarSemTokenAsync(client, "admin-bloq", "senha-admin");
        Assert.Equal(HttpStatusCode.OK, liberado.StatusCode);
    }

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

    private async Task<UsuarioGestaoItem> BootstrapAsync(HttpClient client, Guid lojaId, string username, string senha)
    {
        var resposta = await EnviarInicialAsync(client, lojaId, username, senha);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<UsuarioGestaoItem>(Json);
        Assert.NotNull(criada);
        return criada;
    }

    private static async Task<HttpResponseMessage> EnviarInicialAsync(HttpClient client, Guid lojaId, string username, string senha)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/inicial")
        {
            Content = JsonContent.Create(new UsuarioInicialRequest(lojaId, username, username, senha, "1234"))
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        return await client.SendAsync(pedido);
    }

    private static async Task<SessaoResponse> EntrarAsync(HttpClient client, string username, string senha)
    {
        var resposta = await EntrarSemTokenAsync(client, username, senha);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var sessao = await resposta.Content.ReadFromJsonAsync<SessaoResponse>();
        Assert.NotNull(sessao);
        return sessao;
    }

    private static Task<HttpResponseMessage> EntrarSemTokenAsync(HttpClient client, string username, string senha)
    {
        client.DefaultRequestHeaders.Authorization = null;
        return client.PostAsJsonAsync("/api/sessoes", new SessaoPedido(username, senha));
    }

    private static void Autenticar(HttpClient client, string token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static object Lote(Acesso acesso, Guid operadorId)
        => new
        {
            Vendas = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    CashRegisterId = Guid.NewGuid(),
                    TerminalId = acesso.TerminalId,
                    StoreId = acesso.LojaId,
                    OperatorId = operadorId,
                    Status = "Completed",
                    Origin = "Pos",
                    TicketNumber = $"T-{Guid.NewGuid():N}"[..12],
                    Subtotal = 10m,
                    Total = 10m,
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

    private sealed record Acesso(Guid LojaId, Guid TerminalId, string Token);
}
