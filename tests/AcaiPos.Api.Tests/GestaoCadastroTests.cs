using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Fiscal;
using AcaiPos.Api.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class GestaoCadastroTests
{
    private const string Cnpj = "12345678000195";

    [Fact]
    public async Task Pessoa_Sem_Catalogo_Recebe_403()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "g403");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PessoaSemCatalogo(ambiente.LojaId));
        var negado = await ambiente.Client.GetAsync("/api/gestao/categorias");
        Assert.Equal(HttpStatusCode.Forbidden, negado.StatusCode);
        Assert.Contains("Sem permissão", await negado.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);
        Assert.Equal(HttpStatusCode.OK, (await ambiente.Client.GetAsync("/api/gestao/categorias")).StatusCode);
    }

    [Fact]
    public async Task Logo_Da_Loja_Começa_Vazia_E_Aceita_Outra()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "logo");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PessoaSemCatalogo(ambiente.LojaId));
        var leitura = await ambiente.Client.GetAsync("/api/gestao/logo");
        Assert.Equal(HttpStatusCode.OK, leitura.StatusCode);
        Assert.True(string.IsNullOrWhiteSpace((await leitura.Content.ReadFromJsonAsync<LogoGestao>())!.Logo));
        var nova = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 });
        Assert.Equal(HttpStatusCode.Forbidden, (await ambiente.Client.PutAsJsonAsync("/api/gestao/logo", new LogoGestao { Logo = nova })).StatusCode);

        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);
        var gravada = await ambiente.Client.PutAsJsonAsync("/api/gestao/logo", new LogoGestao { Logo = nova });
        Assert.Equal(HttpStatusCode.OK, gravada.StatusCode);
        Assert.Equal(nova, (await gravada.Content.ReadFromJsonAsync<LogoGestao>())!.Logo);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            Assert.Equal(nova, (await db.Stores.SingleAsync(item => item.Id == ambiente.LojaId)).Logo);
        }

        var removida = await ambiente.Client.PutAsJsonAsync("/api/gestao/logo", new LogoGestao());
        Assert.Equal(HttpStatusCode.OK, removida.StatusCode);
        Assert.True(string.IsNullOrWhiteSpace((await removida.Content.ReadFromJsonAsync<LogoGestao>())!.Logo));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            Assert.True(string.IsNullOrWhiteSpace((await db.Stores.SingleAsync(item => item.Id == ambiente.LojaId)).Logo));
        }
    }

    [Fact]
    public async Task Produto_Muda_O_Preco_Da_Sessao_E_Preserva_O_Saldo_Da_Outra_Loja()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var lojaA = await InscreverAsync(client, "LOJA-GA", "PDV-GA");
        await BootstrapAsync(client, lojaA.LojaId, "admin-ga");
        var lojaB = await InscreverAsync(client, "LOJA-GB", "PDV-GB");
        var pessoa = await EntrarAsync(client, "admin-ga");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pessoa);

        var categoria = await client.PostAsJsonAsync("/api/gestao/categorias", new CategoriaGestao
        {
            Name = "Tigelas",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, categoria.StatusCode);
        var categoriaId = (await categoria.Content.ReadFromJsonAsync<CategoriaGestao>())!.Id;

        var criado = await client.PostAsJsonAsync("/api/gestao/produtos", new ProdutoGestao
        {
            Name = "Açaí 500",
            Sku = "ACAI-500",
            CategoryIds = [categoriaId],
            SalePrice = 12m,
            CostPrice = 4m,
            UnitOfMeasure = "UN",
            IsActive = true,
            Ncm = "20079990"
        });
        Assert.Equal(HttpStatusCode.OK, criado.StatusCode);
        var produto = (await criado.Content.ReadFromJsonAsync<ProdutoGestao>())!;
        Assert.Equal(12m, produto.SalePrice);
        Assert.Equal(0m, produto.StockQuantity);
        Assert.Contains(categoriaId, produto.CategoryIds);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            Assert.Equal(12m, (await db.PrecosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaB.LojaId)).SalePrice);
            Assert.Equal(0m, (await db.SaldosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaB.LojaId)).Quantity);
            (await db.SaldosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaA.LojaId)).Definir(3m, DateTime.UtcNow);
            (await db.SaldosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaB.LojaId)).Definir(7m, DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        produto.SalePrice = 20m;
        produto.CostPrice = 6m;
        var atualizado = await client.PutAsJsonAsync("/api/gestao/produtos/" + produto.Id, produto);
        Assert.Equal(HttpStatusCode.OK, atualizado.StatusCode);
        var gravado = (await atualizado.Content.ReadFromJsonAsync<ProdutoGestao>())!;
        Assert.Equal(20m, gravado.SalePrice);
        Assert.Equal(3m, gravado.StockQuantity);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            Assert.Equal(20m, (await db.PrecosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaA.LojaId)).SalePrice);
            Assert.Equal(6m, (await db.PrecosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaA.LojaId)).CostPrice);
            Assert.Equal(12m, (await db.PrecosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaB.LojaId)).SalePrice);
            Assert.Equal(3m, (await db.SaldosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaA.LojaId)).Quantity);
            Assert.Equal(7m, (await db.SaldosLoja.SingleAsync(item => item.ProductId == produto.Id && item.LojaId == lojaB.LojaId)).Quantity);
        }
    }

    [Fact]
    public async Task Imagens_Substituem_O_Conjunto_E_Encerram_A_Que_Saiu()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "gimg");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);
        var criado = await ambiente.Client.PostAsJsonAsync("/api/gestao/produtos", new ProdutoGestao
        {
            Name = "Açaí com foto",
            Sku = "ACAI-FOTO",
            SalePrice = 10m,
            UnitOfMeasure = "UN",
            IsActive = true,
            Ncm = "20079990"
        });
        Assert.Equal(HttpStatusCode.OK, criado.StatusCode);
        var produto = (await criado.Content.ReadFromJsonAsync<ProdutoGestao>())!;
        var primeira = Convert.ToBase64String(new byte[] { 1, 2, 3 });
        var segunda = Convert.ToBase64String(new byte[] { 4, 5, 6 });

        var gravadas = await ambiente.Client.PutAsJsonAsync("/api/gestao/produtos/" + produto.Id + "/imagens", new ImagensProdutoGestao
        {
            Imagens =
            [
                new ImagemProdutoGestao { Conteudo = primeira },
                new ImagemProdutoGestao { Conteudo = segunda, EhVitrine = true }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, gravadas.StatusCode);
        var conjunto = (await gravadas.Content.ReadFromJsonAsync<ImagensProdutoGestao>())!;
        Assert.Equal(2, conjunto.Imagens.Count);
        Assert.Equal(1, conjunto.Imagens[0].Ordem);
        Assert.Equal(2, conjunto.Imagens[1].Ordem);
        Assert.False(conjunto.Imagens[0].EhVitrine);
        Assert.True(conjunto.Imagens[1].EhVitrine);
        var vitrine = conjunto.Imagens[1].Id;

        var reduzido = await ambiente.Client.PutAsJsonAsync("/api/gestao/produtos/" + produto.Id + "/imagens", new ImagensProdutoGestao
        {
            Imagens = [new ImagemProdutoGestao { Id = vitrine, Conteudo = segunda, EhVitrine = true }]
        });
        Assert.Equal(HttpStatusCode.OK, reduzido.StatusCode);
        var restante = Assert.Single((await reduzido.Content.ReadFromJsonAsync<ImagensProdutoGestao>())!.Imagens);
        Assert.Equal(vitrine, restante.Id);
        Assert.True(restante.EhVitrine);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var linhas = await db.ProductImages.Where(item => item.ProductId == produto.Id).ToListAsync();
        Assert.Equal(2, linhas.Count);
        Assert.NotNull(Assert.Single(linhas, item => item.Id != vitrine).DeletedAt);
        Assert.Null(linhas.Single(item => item.Id == vitrine).DeletedAt);
    }

    [Fact]
    public async Task Cliente_Gravado_Aparece_Na_Descida()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "gcli");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);
        var criado = await ambiente.Client.PostAsJsonAsync("/api/gestao/clientes", new ClienteGestao
        {
            Nome = "Ana Gestao",
            Documento = "123.456.789-09",
            Telefone = "11988887777"
        });
        Assert.Equal(HttpStatusCode.OK, criado.StatusCode);
        var cliente = (await criado.Content.ReadFromJsonAsync<ClienteGestao>())!;
        Assert.Equal("12345678909", cliente.Documento);

        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenTerminal);
        var descida = await ambiente.Client.GetFromJsonAsync<PessoasRemotas>("/api/clientes");
        var recebido = Assert.Single(descida!.Pessoas, item => item.Id == cliente.Id);
        Assert.Equal("Ana Gestao", recebido.Nome);
        Assert.Equal("12345678909", recebido.Documento);
    }

    [Fact]
    public async Task Fornecedor_Com_Cnpj_Repetido_Recebe_409()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "gfor");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);
        var criado = await ambiente.Client.PostAsJsonAsync("/api/gestao/fornecedores", new FornecedorGestao
        {
            Cnpj = Cnpj,
            Nome = "Polpa Norte",
            Municipio = "Belém",
            Uf = "pa"
        });
        Assert.Equal(HttpStatusCode.OK, criado.StatusCode);
        var fornecedor = (await criado.Content.ReadFromJsonAsync<FornecedorGestao>())!;
        Assert.Equal("PA", fornecedor.Uf);

        var repetido = await ambiente.Client.PostAsJsonAsync("/api/gestao/fornecedores", new FornecedorGestao
        {
            Cnpj = "12.345.678/0001-95",
            Nome = "Outra Polpa"
        });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        fornecedor.Nome = "Polpa Norte Ltda";
        fornecedor.Cnpj = "00000000000000";
        var atualizado = await ambiente.Client.PutAsJsonAsync("/api/gestao/fornecedores/" + fornecedor.Id, fornecedor);
        Assert.Equal(HttpStatusCode.OK, atualizado.StatusCode);
        var gravado = (await atualizado.Content.ReadFromJsonAsync<FornecedorGestao>())!;
        Assert.Equal("Polpa Norte Ltda", gravado.Nome);
        Assert.Equal(Cnpj, gravado.Cnpj);
    }

    [Fact]
    public async Task Lista_Paginada_Filtra_Sem_Trazer_O_Volume_Inteiro()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "gpag");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);

        Guid marcado = Guid.Empty;
        for (var indice = 1; indice <= 25; indice++)
        {
            var corpo = new ClienteGestao { Nome = $"Cliente {indice:00}" };
            if (indice == 7)
                corpo.Documento = "12345678909";
            var criado = await ambiente.Client.PostAsJsonAsync("/api/gestao/clientes", corpo);
            Assert.Equal(HttpStatusCode.OK, criado.StatusCode);
            if (indice == 7)
                marcado = (await criado.Content.ReadFromJsonAsync<ClienteGestao>())!.Id;
        }

        var pagina = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ClienteGestao>>("/api/gestao/clientes?pagina=2&tamanho=10");
        Assert.NotNull(pagina);
        Assert.Equal(25, pagina.Total);
        Assert.Equal(2, pagina.Pagina);
        Assert.Equal(10, pagina.Itens.Count);
        Assert.Equal("Cliente 11", pagina.Itens[0].Nome);
        Assert.DoesNotContain(pagina.Itens, item => item.Nome == "Cliente 01");

        var nome = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ClienteGestao>>("/api/gestao/clientes?campo=nome&termo=Cliente%2007");
        Assert.Equal(marcado, Assert.Single(nome!.Itens).Id);

        var documento = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ClienteGestao>>(
            "/api/gestao/clientes?campo=documento&termo=" + Uri.EscapeDataString("123.456.789-09"));
        Assert.Equal(marcado, Assert.Single(documento!.Itens).Id);

        var porId = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ClienteGestao>>(
            "/api/gestao/clientes?campo=id&termo=" + marcado.ToString()[..8]);
        Assert.Contains(porId!.Itens, item => item.Id == marcado);

        using (var usuarios = System.Text.Json.JsonDocument.Parse(await ambiente.Client.GetStringAsync("/api/usuarios?tamanho=1")))
        {
            Assert.True(usuarios.RootElement.GetProperty("total").GetInt32() >= 1);
            Assert.Equal(1, usuarios.RootElement.GetProperty("itens").GetArrayLength());
            Assert.DoesNotContain("pinHash", usuarios.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }

        var categoria = await ambiente.Client.PostAsJsonAsync("/api/gestao/categorias", new CategoriaGestao
        {
            Name = "Tigelas",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, categoria.StatusCode);
        var categoriaId = (await categoria.Content.ReadFromJsonAsync<CategoriaGestao>())!.Id;
        Assert.Equal(HttpStatusCode.OK, (await ambiente.Client.PostAsJsonAsync("/api/gestao/produtos", new ProdutoGestao
        {
            Name = "Açaí 500",
            Sku = "ACAI-500",
            CategoryIds = [categoriaId],
            SalePrice = 12m,
            UnitOfMeasure = "UN",
            IsActive = true
        })).StatusCode);

        var produtos = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ProdutoGestao>>("/api/gestao/produtos?campo=nome&termo=ACAI-500");
        var produto = Assert.Single(produtos!.Itens);
        Assert.Contains("Tigelas", produto.CategoryNames);
        var porSku = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ProdutoGestao>>("/api/gestao/produtos?campo=sku&termo=ACAI-500");
        Assert.Equal(produto.Id, Assert.Single(porSku!.Itens).Id);
        var soNome = await ambiente.Client.GetFromJsonAsync<PaginaGestao<ProdutoGestao>>("/api/gestao/produtos?campo=produto&termo=ACAI-500");
        Assert.Empty(soNome!.Itens);
    }

    [Fact]
    public async Task Reserva_De_Ean_Segue_A_Faixa_E_Pula_Codigo_Ocupado()
    {
        using var factory = new ApiFactory();
        var ambiente = await PrepararAsync(factory, "ean");
        ambiente.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ambiente.TokenPessoa);

        var fiscal = await ambiente.Client.GetFromJsonAsync<FiscalGestao>("/api/gestao/fiscal");
        Assert.NotNull(fiscal);
        Assert.Equal(13, fiscal.EanPadrao);

        var categoria = await ambiente.Client.PostAsJsonAsync("/api/gestao/categorias", new CategoriaGestao
        {
            Name = "Barras",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, categoria.StatusCode);
        var categoriaId = (await categoria.Content.ReadFromJsonAsync<CategoriaGestao>())!.Id;
        var ocupado = GeradorEan.Montar(GeradorEan.Ean13, 0);

        Assert.Equal(HttpStatusCode.OK, (await ambiente.Client.PostAsJsonAsync("/api/gestao/produtos", new ProdutoGestao
        {
            Name = "Granola",
            Sku = "GRA",
            Barcode = ocupado,
            CategoryIds = [categoriaId],
            SalePrice = 10m,
            UnitOfMeasure = "UN",
            IsActive = true,
            Ncm = "20079990"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ambiente.Client.PostAsJsonAsync("/api/gestao/produtos", new ProdutoGestao
        {
            Name = "Outra granola",
            Sku = "GRA-2",
            Barcode = ocupado,
            CategoryIds = [categoriaId],
            SalePrice = 11m,
            UnitOfMeasure = "UN",
            IsActive = true,
            Ncm = "20079990"
        })).StatusCode);

        var primeira = await ambiente.Client.PostAsync("/api/gestao/ean?tipo=13", null);
        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        var codigo1 = (await primeira.Content.ReadFromJsonAsync<EanGestao>())!;
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean13, 1), codigo1.Codigo);

        var segunda = await ambiente.Client.PostAsync("/api/gestao/ean?tipo=13", null);
        var codigo2 = (await segunda.Content.ReadFromJsonAsync<EanGestao>())!;
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean13, 2), codigo2.Codigo);
        Assert.NotEqual(codigo1.Codigo, codigo2.Codigo);

        fiscal.EanPadrao = 8;
        var salvo = await ambiente.Client.PutAsJsonAsync("/api/gestao/fiscal", fiscal);
        Assert.Equal(HttpStatusCode.OK, salvo.StatusCode);
        Assert.Equal(8, (await salvo.Content.ReadFromJsonAsync<FiscalGestao>())!.EanPadrao);

        var oitavo = await ambiente.Client.PostAsync("/api/gestao/ean", null);
        var codigo8 = (await oitavo.Content.ReadFromJsonAsync<EanGestao>())!;
        Assert.Equal(GeradorEan.Ean8, codigo8.Tipo);
        Assert.Equal(GeradorEan.Montar(GeradorEan.Ean8, 0), codigo8.Codigo);

        Assert.Equal(HttpStatusCode.BadRequest, (await ambiente.Client.PostAsync("/api/gestao/ean?tipo=12", null)).StatusCode);
    }

    private static async Task<Ambiente> PrepararAsync(ApiFactory factory, string sufixo)
    {
        var client = factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-" + sufixo, "PDV-" + sufixo);
        await BootstrapAsync(client, acesso.LojaId, "admin-" + sufixo);
        var pessoa = await EntrarAsync(client, "admin-" + sufixo);
        return new Ambiente(client, acesso.LojaId, pessoa, acesso.Token);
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

    private static async Task BootstrapAsync(HttpClient client, Guid lojaId, string username)
    {
        using var inicial = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/inicial")
        {
            Content = JsonContent.Create(new UsuarioInicialRequest(lojaId, "Admin", username, "senha-admin", "1234"))
        };
        inicial.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(inicial)).StatusCode);
    }

    private static async Task<string> EntrarAsync(HttpClient client, string username)
    {
        var sessao = await client.PostAsJsonAsync("/api/sessoes", new SessaoPedido(username, "senha-admin"));
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        return (await sessao.Content.ReadFromJsonAsync<SessaoResponse>())!.AccessToken;
    }

    private static string PessoaSemCatalogo(Guid lojaId)
    {
        static string Url(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var header = Url(Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));
        var exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var corpo = Url(Encoding.UTF8.GetBytes(
            "{\"iss\":\"" + Politicas.Emissor + "\",\"aud\":\"" + Politicas.AudienciaPessoa + "\",\"" + Politicas.ClaimUso + "\":\"" + Politicas.UsoPessoa + "\",\"store_id\":\"" + lojaId + "\",\"sub\":\"" + Guid.NewGuid() + "\",\"exp\":" + exp + "}"));
        var dados = Encoding.ASCII.GetBytes(header + "." + corpo);
        var assinatura = Url(HMACSHA256.HashData(Encoding.UTF8.GetBytes(new string('k', 48)), dados));
        return header + "." + corpo + "." + assinatura;
    }

    private sealed record Acesso(Guid LojaId, string Token);

    private sealed record Ambiente(HttpClient Client, Guid LojaId, string TokenPessoa, string TokenTerminal);
}
