using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class EmpresaCompartilhadaTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public EmpresaCompartilhadaTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Duas_Lojas_Compartilham_O_Mestre_E_Separam_Preco_E_Saldo()
    {
        var client = _factory.CreateClient();
        var lojaA = await InscreverAsync(client, "LOJA-EMP-A", "PDV-EMP-A");
        var categoriaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        var clienteId = Guid.NewGuid();

        Autenticar(client, lojaA.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/catalogo/semeadura", new
        {
            Categorias = new[] { new { Id = categoriaId, Name = "Bowls", IsActive = true } },
            Produtos = new[]
            {
                new
                {
                    Id = produtoId,
                    Name = "Açaí",
                    Sku = "ACAI-EMP",
                    CategoryIds = new[] { categoriaId },
                    SalePrice = 15m,
                    StockQuantity = 4m,
                    UnitOfMeasure = "UN",
                    IsActive = true,
                    Ncm = "20079990",
                    Cfop = "5102",
                    Csosn = "102"
                }
            }
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = clienteId,
            Nome = "Ana",
            Documento = "123.456.789-09"
        })).StatusCode);

        using (var inicial = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/inicial")
        {
            Content = JsonContent.Create(new UsuarioInicialRequest(lojaA.LojaId, "Admin", "admin-emp", "senha-admin", "1234"))
        })
        {
            inicial.Headers.Add("X-Chave-Admin", "chave-admin-teste");
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(inicial)).StatusCode);
        }

        var lojaB = await InscreverAsync(client, "LOJA-EMP-B", "PDV-EMP-B");
        Assert.Equal(EmpresaDoToken(lojaA.Token), EmpresaDoToken(lojaB.Token));

        Autenticar(client, lojaB.Token);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/catalogo/semeadura", new
        {
            Produtos = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    Name = "Outro",
                    Sku = "OUTRO-EMP",
                    CategoryIds = Array.Empty<Guid>(),
                    SalePrice = 9m,
                    UnitOfMeasure = "UN",
                    IsActive = true
                }
            }
        })).StatusCode);

        var catalogoB = await client.GetFromJsonAsync<CatalogoRemoto>("/api/catalogo");
        var produtoB = Assert.Single(catalogoB!.Produtos);
        Assert.Equal(produtoId, produtoB.Id);
        Assert.Equal(lojaB.LojaId, produtoB.LojaId);
        Assert.Equal(15m, produtoB.SalePrice);
        Assert.Equal(0m, produtoB.StockQuantity);

        var pessoasB = await client.GetFromJsonAsync<PessoasRemotas>("/api/clientes");
        Assert.Contains(pessoasB!.Pessoas, item => item.Id == clienteId && item.Nome == "Ana");

        var usuariosB = await client.GetStringAsync("/api/usuarios");
        Assert.Contains("admin-emp", usuariosB, StringComparison.Ordinal);

        var repetido = await client.PostAsJsonAsync("/api/clientes", new
        {
            Id = Guid.NewGuid(),
            Nome = "Outra Ana",
            Documento = "12345678909"
        });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/catalogo/precos", new
        {
            Id = produtoId,
            SalePrice = 22m,
            UpdatedAt = DateTime.UtcNow
        })).StatusCode);

        var movimento = await client.PostAsJsonAsync("/api/lotes", new
        {
            MovimentacoesEstoque = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    ProductId = produtoId,
                    Type = "Sale",
                    Quantity = -1m,
                    PreviousQuantity = 0m,
                    ResultingQuantity = -1m,
                    Reason = "Venda"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, movimento.StatusCode);

        catalogoB = await client.GetFromJsonAsync<CatalogoRemoto>("/api/catalogo");
        produtoB = Assert.Single(catalogoB!.Produtos);
        Assert.Equal(22m, produtoB.SalePrice);
        Assert.Equal(-1m, produtoB.StockQuantity);

        Autenticar(client, lojaA.Token);
        var catalogoA = await client.GetFromJsonAsync<CatalogoRemoto>("/api/catalogo");
        var produtoA = Assert.Single(catalogoA!.Produtos);
        Assert.Equal(produtoId, produtoA.Id);
        Assert.Equal(15m, produtoA.SalePrice);
        Assert.Equal(4m, produtoA.StockQuantity);

        var segundoProduto = Guid.NewGuid();
        using var gravacao = new HttpRequestMessage(HttpMethod.Post, "/api/catalogo/produtos")
        {
            Content = JsonContent.Create(new
            {
                Id = segundoProduto,
                LojaId = lojaA.LojaId,
                Name = "Cupuaçu",
                Sku = "CUPU-EMP",
                CategoryIds = new[] { categoriaId },
                SalePrice = 9m,
                StockQuantity = 2m,
                UnitOfMeasure = "UN",
                IsActive = true,
                Ncm = "20079990",
                Cfop = "5102",
                Csosn = "102"
            })
        };
        gravacao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(gravacao)).StatusCode);

        catalogoA = await client.GetFromJsonAsync<CatalogoRemoto>("/api/catalogo");
        Assert.Equal(2m, catalogoA!.Produtos.Single(item => item.Id == segundoProduto).StockQuantity);
        Assert.Equal(9m, catalogoA.Produtos.Single(item => item.Id == segundoProduto).SalePrice);

        Autenticar(client, lojaB.Token);
        catalogoB = await client.GetFromJsonAsync<CatalogoRemoto>("/api/catalogo");
        Assert.Equal(0m, catalogoB!.Produtos.Single(item => item.Id == segundoProduto).StockQuantity);
        Assert.Equal(9m, catalogoB.Produtos.Single(item => item.Id == segundoProduto).SalePrice);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        Assert.Equal(1, await db.Empresas.CountAsync());
        Assert.Equal(2, await db.Products.CountAsync());
        Assert.Equal(2, await db.PrecosLoja.CountAsync(item => item.ProductId == produtoId));
        Assert.Equal(4m, (await db.SaldosLoja.SingleAsync(item => item.ProductId == produtoId && item.LojaId == lojaA.LojaId)).Quantity);
        Assert.Equal(-1m, (await db.SaldosLoja.SingleAsync(item => item.ProductId == produtoId && item.LojaId == lojaB.LojaId)).Quantity);
    }

    private static async Task<Acesso> InscreverAsync(HttpClient client, string loja, string terminal)
    {
        using var inscricao = new HttpRequestMessage(HttpMethod.Post, "/api/inscricoes")
        {
            Content = JsonContent.Create(new InscricaoRequest(loja, loja, terminal, terminal))
        };
        inscricao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(inscricao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var criada = (await resposta.Content.ReadFromJsonAsync<InscricaoResponse>())!;
        var tokenResposta = await client.PostAsJsonAsync("/api/tokens", new TokenRequest(criada.TerminalId, criada.Segredo));
        var token = (await tokenResposta.Content.ReadFromJsonAsync<TokenResponse>())!;
        return new Acesso(criada.LojaId, token.AccessToken);
    }

    private static void Autenticar(HttpClient client, string token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static Guid EmpresaDoToken(string token)
    {
        var carga = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        carga = carga.PadRight(carga.Length + (4 - carga.Length % 4) % 4, '=');
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(carga)));
        return json.RootElement.GetProperty("empresa_id").GetGuid();
    }

    private sealed record Acesso(Guid LojaId, string Token);
}
