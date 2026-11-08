using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Enums;
using AcaiPos.Hub.Persistence;
using AcaiPos.Hub.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Hub.Tests;

public class HubTests : IDisposable
{
    private readonly HubFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Hub_So_Le_Catalogo_E_O_Orcamento_Nao_Mexe_No_Saldo()
    {
        var lojaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            db.Cursores.Add(new CursorDescida { Id = 1, LojaId = lojaId });
            db.Produtos.Add(new EspelhoProduto
            {
                Id = produtoId,
                LojaId = lojaId,
                Name = "Açaí",
                Sku = "ACAI",
                SalePrice = 12m,
                StockQuantity = 5m,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var gravarCatalogo = await client.PostAsJsonAsync("/api/catalogo", new { });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, gravarCatalogo.StatusCode);
        var gravarVendedor = await client.PostAsJsonAsync("/api/vendedores", new { nome = "Bia" });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, gravarVendedor.StatusCode);
        var gravarPessoa = await client.PostAsJsonAsync("/api/clientes", new { nome = "Ana" });
        Assert.Equal(HttpStatusCode.OK, gravarPessoa.StatusCode);

        var catalogo = await client.GetFromJsonAsync<CatalogoHub>("/api/catalogo");
        Assert.NotNull(catalogo);
        Assert.Equal(5m, catalogo.Produtos.Single().StockQuantity);

        var pedido = new OrcamentoRemoto
        {
            ClienteId = Guid.NewGuid(),
            ClienteNome = "Ana",
            VendedorId = Guid.NewGuid(),
            VendedorNome = "Bia",
            Itens =
            [
                new ItemOrcamentoRemoto
                {
                    ProductId = produtoId,
                    ProductName = "Açaí",
                    ProductSku = "ACAI",
                    Quantity = 2,
                    UnitPrice = 12m
                }
            ]
        };
        var gravado = await client.PostAsJsonAsync("/api/orcamentos", pedido);
        Assert.Equal(HttpStatusCode.OK, gravado.StatusCode);
        var orcamento = await gravado.Content.ReadFromJsonAsync<OrcamentoRemoto>();
        Assert.NotNull(orcamento);

        var catalogoDepois = await client.GetFromJsonAsync<CatalogoHub>("/api/catalogo");
        Assert.Equal(5m, catalogoDepois!.Produtos.Single().StockQuantity);

        var assumido = await client.PostAsync($"/api/orcamentos/{orcamento.Id}/assumir", null);
        Assert.Equal(HttpStatusCode.OK, assumido.StatusCode);
        var deNovo = await client.PostAsync($"/api/orcamentos/{orcamento.Id}/assumir", null);
        Assert.Equal(HttpStatusCode.Conflict, deNovo.StatusCode);

        var abertos = await client.GetFromJsonAsync<List<OrcamentoRemoto>>("/api/orcamentos");
        Assert.NotNull(abertos);
        Assert.Empty(abertos);
    }

    [Fact]
    public async Task Orcamento_Aberto_Edita_Assumido_Trava_E_Liberar_Devolve()
    {
        var lojaId = Guid.NewGuid();
        var categoriaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        var formaId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            db.Cursores.Add(new CursorDescida { Id = 1, LojaId = lojaId });
            db.Categorias.Add(new EspelhoCategoria
            {
                Id = categoriaId,
                LojaId = lojaId,
                Name = "Tigelas",
                IsActive = true,
                IsDefault = true
            });
            db.Produtos.Add(new EspelhoProduto
            {
                Id = produtoId,
                LojaId = lojaId,
                Name = "Açaí",
                Sku = "ACAI",
                Barcode = "789",
                CategoryIdsJson = JsonSerializer.Serialize(new[] { categoriaId }, JsonLote.Opcoes),
                SalePrice = 12m,
                IsActive = true
            });
            db.Formas.Add(new EspelhoForma
            {
                Id = formaId,
                LojaId = lojaId,
                Descricao = "Pix",
                IsEnable = true
            });
            db.Usuarios.Add(new EspelhoUsuario
            {
                Id = Guid.NewGuid(),
                LojaId = lojaId,
                Nome = "Operador",
                Username = "operador",
                PinHash = PinHasher.Hash("1234"),
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var catalogo = await client.GetFromJsonAsync<CatalogoHub>("/api/catalogo");
        Assert.Equal("Tigelas", catalogo!.Categorias.Single().Name);
        Assert.Equal("789", catalogo.Produtos.Single().Barcode);
        Assert.Equal(categoriaId, catalogo.Produtos.Single().CategoryIds.Single());

        var sessao = await client.PostAsJsonAsync("/api/sessao", new SessaoPedido { Username = "Operador", Pin = "1234" });
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        var pinErrado = await client.PostAsJsonAsync("/api/sessao", new SessaoPedido { Username = "operador", Pin = "0000" });
        Assert.Equal(HttpStatusCode.Unauthorized, pinErrado.StatusCode);

        var pedido = new OrcamentoRemoto
        {
            FormaPagamentoId = formaId,
            FormaPagamentoDescricao = "Pix",
            Itens = [new ItemOrcamentoRemoto { ProductId = produtoId, ProductName = "Açaí", ProductSku = "ACAI", Quantity = 1, UnitPrice = 12m }]
        };
        var gravado = await (await client.PostAsJsonAsync("/api/orcamentos", pedido)).Content.ReadFromJsonAsync<OrcamentoRemoto>();
        Assert.Equal(formaId, gravado!.FormaPagamentoId);

        pedido.Id = gravado.Id;
        pedido.Itens[0].Quantity = 3;
        var atualizado = await client.PutAsJsonAsync($"/api/orcamentos/{gravado.Id}", pedido);
        Assert.Equal(HttpStatusCode.OK, atualizado.StatusCode);
        var corpo = await atualizado.Content.ReadFromJsonAsync<OrcamentoRemoto>();
        Assert.Equal(3m, corpo!.Itens.Single().Quantity);

        var assumido = await client.PostAsync($"/api/orcamentos/{gravado.Id}/assumir", null);
        Assert.Equal(HttpStatusCode.OK, assumido.StatusCode);
        var edicaoTravada = await client.PutAsJsonAsync($"/api/orcamentos/{gravado.Id}", pedido);
        Assert.Equal(HttpStatusCode.Conflict, edicaoTravada.StatusCode);

        var liberado = await client.PostAsync($"/api/orcamentos/{gravado.Id}/liberar", null);
        Assert.Equal(HttpStatusCode.OK, liberado.StatusCode);
        var abertos = await client.GetFromJsonAsync<List<OrcamentoRemoto>>("/api/orcamentos");
        Assert.Equal(gravado.Id, abertos!.Single().Id);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/orcamentos/{gravado.Id}/assumir", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/orcamentos/{gravado.Id}/efetivar", null)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<OrcamentoRemoto>>("/api/orcamentos"))!);
        var devolver = await client.PostAsync($"/api/orcamentos/{gravado.Id}/liberar", null);
        Assert.Equal(HttpStatusCode.Conflict, devolver.StatusCode);
    }

    [Fact]
    public async Task Orcamentos_Sem_Data_Lista_Abertos_E_Com_Periodo_Corta_Pelo_Dia()
    {
        var lojaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            db.Cursores.Add(new CursorDescida { Id = 1, LojaId = lojaId });
            db.Produtos.Add(new EspelhoProduto
            {
                Id = produtoId,
                LojaId = lojaId,
                Name = "Açaí",
                Sku = "ACAI",
                SalePrice = 12m,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var pedido = new OrcamentoRemoto
        {
            Itens = [new ItemOrcamentoRemoto { ProductId = produtoId, ProductName = "Açaí", ProductSku = "ACAI", Quantity = 1, UnitPrice = 12m }]
        };
        var gravado = await (await client.PostAsJsonAsync("/api/orcamentos", pedido)).Content.ReadFromJsonAsync<OrcamentoRemoto>();
        Assert.NotNull(gravado);

        var todos = await client.GetFromJsonAsync<List<OrcamentoRemoto>>("/api/orcamentos");
        Assert.Equal(gravado.Id, todos!.Single().Id);

        var hoje = DateTime.Today.ToString("yyyy-MM-dd");
        var noDia = await client.GetFromJsonAsync<List<OrcamentoRemoto>>($"/api/orcamentos?de={hoje}&ate={hoje}");
        Assert.Equal(gravado.Id, noDia!.Single().Id);

        var amanha = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
        var fora = await client.GetFromJsonAsync<List<OrcamentoRemoto>>($"/api/orcamentos?de={amanha}&ate={amanha}");
        Assert.NotNull(fora);
        Assert.Empty(fora);
    }

    [Fact]
    public async Task Pedido_Da_PreVenda_Nasce_Pendente_E_Recusa_Atualizacao_Velha()
    {
        var lojaId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            db.Cursores.Add(new CursorDescida { Id = 1, LojaId = lojaId });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var pedido = new PedidoRemoto
        {
            Canal = CanalPedido.PreVenda,
            Numero = "P1",
            TipoEntrega = TipoEntregaPedido.Retirada,
            Pagamento = SituacaoPagamentoPedido.Pendente,
            FormaPagamentoDescricao = "PIX",
            Itens =
            [
                new PedidoItemRemoto
                {
                    ProductId = Guid.NewGuid(),
                    ProductName = "Açaí",
                    ProductSku = "ACAI",
                    Quantity = 1,
                    UnitPrice = 18m
                }
            ]
        };

        var gravado = await client.PostAsJsonAsync("/api/pedidos", pedido, JsonLote.Opcoes);
        Assert.Equal(HttpStatusCode.OK, gravado.StatusCode);
        var corpo = await gravado.Content.ReadFromJsonAsync<PedidoRemoto>(JsonLote.Opcoes);
        Assert.NotNull(corpo);
        Assert.Equal(StatusPedido.Recebido, corpo.Status);
        Assert.Equal(SituacaoPagamentoPedido.Pendente, corpo.Pagamento);
        Assert.Equal("PIX", corpo.FormaPagamentoDescricao);
        Assert.Null(corpo.SaleId);

        var hoje = DateTime.Today.ToString("yyyy-MM-dd");
        var lista = await client.GetFromJsonAsync<List<PedidoRemoto>>($"/api/pedidos?de={hoje}&ate={hoje}", JsonLote.Opcoes);
        Assert.Contains(lista!, item => item.Id == corpo.Id);

        await Task.Delay(700);
        var avanco = await client.PostAsJsonAsync(
            $"/api/pedidos/{corpo.Id}/avancar",
            new AtualizacaoPedido { UpdatedAt = corpo.UpdatedAt },
            JsonLote.Opcoes);
        Assert.Equal(HttpStatusCode.OK, avanco.StatusCode);

        var antigo = await client.PostAsJsonAsync(
            $"/api/pedidos/{corpo.Id}/avancar",
            new AtualizacaoPedido { UpdatedAt = corpo.UpdatedAt },
            JsonLote.Opcoes);
        Assert.Equal(HttpStatusCode.Conflict, antigo.StatusCode);
    }
}

public sealed class HubFactory : WebApplicationFactory<Program>
{
    private readonly string _banco = Path.Combine(Path.GetTempPath(), $"acaipos-hub-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Hub:Banco", _banco);
        builder.UseSetting("Hub:EnderecoApi", "");
        builder.UseSetting("Hub:TerminalId", "");
        builder.UseSetting("Hub:Segredo", "");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || !File.Exists(_banco))
            return;

        try
        {
            File.Delete(_banco);
        }
        catch (IOException)
        {
        }
    }
}
