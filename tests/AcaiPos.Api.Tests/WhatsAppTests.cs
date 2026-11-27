using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.WhatsApp;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Api.Tests;

public class WhatsAppTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Cardapio_Lista_Produtos_E_Formas_Da_Loja()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-WA-CARD", "PDV-WA-CARD");
        var produtoId = Guid.NewGuid();
        var pixId = Guid.NewGuid();
        var dinheiroId = Guid.NewGuid();
        await SemearAsync(client, acesso.Token, produtoId, pixId, dinheiroId, Guid.NewGuid());

        var pagina = await client.GetAsync($"/cardapio/{acesso.LojaId}");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        Assert.Contains(acesso.LojaId.ToString(), await pagina.Content.ReadAsStringAsync());

        var dados = await client.GetFromJsonAsync<CardapioDados>($"/cardapio/{acesso.LojaId}/dados", JsonLote.Opcoes);
        Assert.NotNull(dados);
        Assert.Contains(dados.Produtos, item => item.Id == produtoId && item.Preco == 15m);
        Assert.Contains(dados.Formas, item => item.Id == pixId && item.Pix && !item.Cartao);
        Assert.Contains(dados.Formas, item => item.Id == dinheiroId && !item.Pix && !item.Cartao);
        Assert.DoesNotContain(dados.Produtos, item => item.Nome.Contains("custo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Dinheiro_Desce_Sem_Cobranca_E_Repetir_Nao_Abre_Outra_Linha()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-WA-DIN", "PDV-WA-DIN");
        var produtoId = Guid.NewGuid();
        var dinheiroId = Guid.NewGuid();
        await SemearAsync(client, acesso.Token, produtoId, Guid.NewGuid(), dinheiroId, Guid.NewGuid());

        var primeiro = await GravarAsync(client, acesso.LojaId, "ext-dinheiro", produtoId, dinheiroId, "Retirada", "Nenhum", null);
        Assert.Null(primeiro.CopiaECola);
        Assert.Equal(EstadoCobrancaPix.SemCobranca, primeiro.Cobranca);
        Assert.Equal(15m, primeiro.Total);

        var repetido = await GravarAsync(client, acesso.LojaId, "ext-dinheiro", produtoId, dinheiroId, "Retirada", "Nenhum", null);
        Assert.Equal(primeiro.Id, repetido.Id);
        Assert.Equal(primeiro.Numero, repetido.Numero);

        var lote = await ListarAsync(client, acesso.Token);
        var linha = Assert.Single(lote.Pedidos);
        Assert.Equal(primeiro.Id, linha.Pedido.Id);
        Assert.Equal(CanalPedido.WhatsApp, linha.Pedido.Canal);
        Assert.Equal(StatusPedido.Recebido, linha.Pedido.Status);
        Assert.Equal(SituacaoPagamentoPedido.Pendente, linha.Pedido.Pagamento);
        Assert.Equal(EstadoCobrancaPix.SemCobranca, linha.Pedido.CobrancaPix);
        Assert.Null(linha.Pedido.ReferenciaPix);
        Assert.False(linha.Pedido.LevaMaquineta);
        Assert.Equal("granola", Assert.Single(linha.Pedido.Itens).Observacao);
    }

    [Fact]
    public async Task Pix_Agora_Cobra_Na_Hora_E_O_Webhook_Nao_Duplica_O_Pedido()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-WA-PIX", "PDV-WA-PIX");
        var produtoId = Guid.NewGuid();
        var pixId = Guid.NewGuid();
        await SemearAsync(client, acesso.Token, produtoId, pixId, Guid.NewGuid(), Guid.NewGuid());

        var aberto = await GravarAsync(client, acesso.LojaId, "ext-pix", produtoId, pixId, "Retirada", "Agora", null);
        Assert.False(string.IsNullOrWhiteSpace(aberto.CopiaECola));
        Assert.StartsWith("PIX|", aberto.CopiaECola);
        Assert.Equal(EstadoCobrancaPix.Aguardando, aberto.Cobranca);

        var antes = await ListarAsync(client, acesso.Token);
        var linha = Assert.Single(antes.Pedidos);
        Assert.Equal(SituacaoPagamentoPedido.Pendente, linha.Pedido.Pagamento);
        Assert.Equal(EstadoCobrancaPix.Aguardando, linha.Pedido.CobrancaPix);
        Assert.False(string.IsNullOrWhiteSpace(linha.Pedido.ReferenciaPix));

        var recusado = await PixAsync(client, linha.Pedido.ReferenciaPix!, 1m);
        Assert.Equal(HttpStatusCode.OK, recusado.StatusCode);
        var ainda = await ConsultarAsync(client, aberto.Id, aberto.Token);
        Assert.Equal(EstadoCobrancaPix.Aguardando, ainda.Cobranca);

        var pago = await PixAsync(client, linha.Pedido.ReferenciaPix!, 15m);
        Assert.Equal(HttpStatusCode.OK, pago.StatusCode);
        var deNovo = await PixAsync(client, linha.Pedido.ReferenciaPix!, 15m);
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);

        var recebido = await ConsultarAsync(client, aberto.Id, aberto.Token);
        Assert.Equal(EstadoCobrancaPix.Recebido, recebido.Cobranca);
        var depois = await ListarAsync(client, acesso.Token);
        var atualizada = Assert.Single(depois.Pedidos);
        Assert.Equal(aberto.Id, atualizada.Pedido.Id);
        Assert.Equal(EstadoCobrancaPix.Recebido, atualizada.Pedido.CobrancaPix);
        Assert.Equal(SituacaoPagamentoPedido.Pendente, atualizada.Pedido.Pagamento);
        Assert.Equal(linha.Pedido.ReferenciaPix, atualizada.Pedido.ReferenciaPix);

        var segredoRuim = new HttpRequestMessage(HttpMethod.Post, "/api/pix/webhook")
        {
            Content = JsonContent.Create(new { txid = "x", valor = 15m, status = "CONCLUIDA" }, options: JsonLote.Opcoes)
        };
        segredoRuim.Headers.Add("X-Pix-Segredo", "errado");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(segredoRuim)).StatusCode);
    }

    [Fact]
    public async Task Entrega_Com_Cartao_Leva_Maquineta_E_Retirada_Nao()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-WA-CARD2", "PDV-WA-CARD2");
        var produtoId = Guid.NewGuid();
        var creditoId = Guid.NewGuid();
        await SemearAsync(client, acesso.Token, produtoId, Guid.NewGuid(), Guid.NewGuid(), creditoId);

        var entrega = await GravarAsync(client, acesso.LojaId, "ext-entrega", produtoId, creditoId, "Entrega", "Nenhum", "Rua 1");
        var retirada = await GravarAsync(client, acesso.LojaId, "ext-retirada", produtoId, creditoId, "Retirada", "Nenhum", null);
        Assert.Null(entrega.CopiaECola);
        Assert.Null(retirada.CopiaECola);

        var lote = await ListarAsync(client, acesso.Token);
        Assert.True(lote.Pedidos.Single(item => item.Pedido.Id == entrega.Id).Pedido.LevaMaquineta);
        Assert.False(lote.Pedidos.Single(item => item.Pedido.Id == retirada.Id).Pedido.LevaMaquineta);
    }

    [Fact]
    public async Task Pix_No_Ato_So_Cobra_Quando_O_Pedido_Fica_Pronto()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-WA-ATO", "PDV-WA-ATO");
        var produtoId = Guid.NewGuid();
        var pixId = Guid.NewGuid();
        await SemearAsync(client, acesso.Token, produtoId, pixId, Guid.NewGuid(), Guid.NewGuid());

        var aberto = await GravarAsync(client, acesso.LojaId, "ext-ato", produtoId, pixId, "Retirada", "NoAto", null);
        Assert.Null(aberto.CopiaECola);
        Assert.Equal(MomentoPix.NoAto, aberto.Momento);
        Assert.Equal(EstadoCobrancaPix.SemCobranca, aberto.Cobranca);
        Assert.Single((await ListarAsync(client, acesso.Token)).Pedidos);

        Autenticar(client, acesso.Token);
        var status = await client.PostAsJsonAsync(
            $"/api/whatsapp/pedidos/{aberto.Id}/status",
            new StatusWhatsApp { Status = StatusPedido.Pronto },
            JsonLote.Opcoes);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);

        var cobrado = await ConsultarAsync(client, aberto.Id, aberto.Token);
        Assert.Equal(EstadoCobrancaPix.Aguardando, cobrado.Cobranca);
        Assert.False(string.IsNullOrWhiteSpace(cobrado.CopiaECola));
    }

    [Fact]
    public async Task Webhook_Recusa_Assinatura_Invalida()
    {
        var client = _factory.CreateClient();
        var corpo = """{"entry":[]}""";
        var ruim = new HttpRequestMessage(HttpMethod.Post, "/webhook/whatsapp")
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };
        ruim.Headers.Add("X-Hub-Signature-256", "sha256=00");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(ruim)).StatusCode);

        var bom = new HttpRequestMessage(HttpMethod.Post, "/webhook/whatsapp")
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };
        bom.Headers.Add("X-Hub-Signature-256", Assinar(corpo));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(bom)).StatusCode);

        var desafio = await client.GetAsync("/webhook/whatsapp?hub.mode=subscribe&hub.verify_token=verificar-teste&hub.challenge=abc123");
        Assert.Equal(HttpStatusCode.OK, desafio.StatusCode);
        Assert.Equal("abc123", await desafio.Content.ReadAsStringAsync());
    }

    private static async Task<PedidoAberto> GravarAsync(
        HttpClient client,
        Guid lojaId,
        string idExterno,
        Guid produtoId,
        Guid formaId,
        string tipo,
        string momento,
        string? endereco)
    {
        var resposta = await client.PostAsJsonAsync($"/cardapio/{lojaId}/pedidos", new
        {
            idExterno,
            nome = "Ana",
            telefone = "11988887777",
            endereco,
            tipoEntrega = tipo,
            formaPagamentoId = formaId,
            momentoPix = momento,
            itens = new[]
            {
                new { productId = produtoId, quantity = 1m, observacao = "granola" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PedidoAberto>(JsonLote.Opcoes))!;
    }

    private static async Task<PedidoAberto> ConsultarAsync(HttpClient client, Guid id, string token)
    {
        var pedido = await client.GetFromJsonAsync<PedidoAberto>($"/cardapio/pedido/{id}?t={token}", JsonLote.Opcoes);
        Assert.NotNull(pedido);
        return pedido;
    }

    private static async Task<LoteWhatsApp> ListarAsync(HttpClient client, string token)
    {
        Autenticar(client, token);
        var lote = await client.GetFromJsonAsync<LoteWhatsApp>("/api/whatsapp/pedidos", JsonLote.Opcoes);
        Assert.NotNull(lote);
        return lote;
    }

    private static async Task<HttpResponseMessage> PixAsync(HttpClient client, string txid, decimal valor)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/pix/webhook")
        {
            Content = JsonContent.Create(new { txid, valor, status = "CONCLUIDA" }, options: JsonLote.Opcoes)
        };
        pedido.Headers.Add("X-Pix-Segredo", "segredo-pix-teste");
        return await client.SendAsync(pedido);
    }

    private static async Task SemearAsync(HttpClient client, string token, Guid produtoId, Guid pixId, Guid dinheiroId, Guid creditoId)
    {
        var categoriaId = Guid.NewGuid();
        Autenticar(client, token);
        var semeadura = await client.PostAsJsonAsync("/api/catalogo/semeadura", new
        {
            Categorias = new[] { new { Id = categoriaId, Name = "Bowls", IsActive = true } },
            Produtos = new[]
            {
                new
                {
                    Id = produtoId,
                    Name = "Açaí",
                    Sku = "ACAI",
                    CategoryIds = new[] { categoriaId },
                    SalePrice = 15m,
                    StockQuantity = 4m,
                    UnitOfMeasure = "UN",
                    IsActive = true,
                    Ncm = "20079990",
                    Cfop = "5102",
                    Csosn = "102"
                }
            },
            FormasPagamento = new[]
            {
                new { Id = pixId, Descricao = "PIX", CodigoTpag = "17", CalculaTroco = false, IsEnable = true, Ordem = 1 },
                new { Id = dinheiroId, Descricao = "Dinheiro", CodigoTpag = "01", CalculaTroco = true, IsEnable = true, Ordem = 2 },
                new { Id = creditoId, Descricao = "Crédito", CodigoTpag = "03", CalculaTroco = false, IsEnable = true, Ordem = 3 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, semeadura.StatusCode);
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

    private static string Assinar(string corpo)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("segredo-app-teste"));
        return "sha256=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(corpo)));
    }

    private sealed record Acesso(Guid LojaId, string Token);
}
