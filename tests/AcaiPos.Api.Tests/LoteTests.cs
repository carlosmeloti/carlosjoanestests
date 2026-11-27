using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class LoteTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Mesmo_Lote_Enviado_Duas_Vezes_Deixa_Uma_Linha_De_Cada_Agregado()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverETokenAsync(client, "LOJA-A", "Loja A", "PDV-A", "Terminal A");
        var vendaId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var pagamentoId = Guid.NewGuid();
        var caixaId = Guid.NewGuid();
        var movimentoCaixaId = Guid.NewGuid();
        var estoqueId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        var operadorId = Guid.NewGuid();

        var primeiro = Lote(
            acesso,
            vendaId,
            itemId,
            pagamentoId,
            caixaId,
            movimentoCaixaId,
            estoqueId,
            produtoId,
            operadorId,
            total: 10m);
        var segunda = Lote(
            acesso,
            vendaId,
            itemId,
            pagamentoId,
            caixaId,
            movimentoCaixaId,
            estoqueId,
            produtoId,
            operadorId,
            total: 12m);

        Autenticar(client, acesso.Token);
        var primeiraResposta = await client.PostAsJsonAsync("/api/lotes", primeiro);
        var segundaResposta = await client.PostAsJsonAsync("/api/lotes", segunda);

        Assert.Equal(HttpStatusCode.OK, primeiraResposta.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segundaResposta.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        Assert.Equal(1, await db.Sales.CountAsync());
        Assert.Equal(1, await db.SaleItems.CountAsync());
        Assert.Equal(1, await db.Payments.CountAsync());
        Assert.Equal(1, await db.CashRegisters.CountAsync());
        Assert.Equal(1, await db.CashMovements.CountAsync());
        Assert.Equal(1, await db.StockMovements.CountAsync());
        Assert.Equal(12m, (await db.Sales.SingleAsync()).Total);
        Assert.Equal(0, await db.DocumentosFiscais.CountAsync(item => item.SaleId == vendaId));
    }

    [Fact]
    public async Task Dois_Deltas_Deixam_Saldo_8_E_O_Mesmo_Id_Nao_Soma_De_Novo()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverETokenAsync(client, "LOJA-SALDO", "Loja Saldo", "PDV-SALDO", "Terminal Saldo");
        var categoriaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        Autenticar(client, acesso.Token);
        var semeadura = await client.PostAsJsonAsync("/api/catalogo/semeadura", new
        {
            Categorias = new[] { new { Id = categoriaId, Name = "Bowls", IsActive = true } },
            Produtos = new[]
            {
                new
                {
                    Id = produtoId,
                    Name = "Açaí",
                    Sku = "ACAI-SALDO",
                    CategoryIds = new[] { categoriaId },
                    SalePrice = 10m,
                    StockQuantity = 10m,
                    UnitOfMeasure = "UN",
                    IsActive = true,
                    Ncm = "20079990",
                    Cfop = "5102",
                    Csosn = "102"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, semeadura.StatusCode);

        var primeiro = Guid.NewGuid();
        var segundo = Guid.NewGuid();
        var lote = new
        {
            MovimentacoesEstoque = new[]
            {
                Movimento(primeiro, produtoId, -1m),
                Movimento(segundo, produtoId, -1m)
            }
        };
        var resposta = await client.PostAsJsonAsync("/api/lotes", lote);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var repetido = new
        {
            MovimentacoesEstoque = new[] { Movimento(primeiro, produtoId, -5m) }
        };
        var deNovo = await client.PostAsJsonAsync("/api/lotes", repetido);
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var saldo = await db.SaldosLoja.SingleAsync(item => item.ProductId == produtoId && item.LojaId == acesso.LojaId);
        Assert.Equal(8m, saldo.Quantity);
        Assert.Equal(2, await db.StockMovements.CountAsync(item => item.ProductId == produtoId));
    }

    [Fact]
    public async Task Zeragem_E_Entrada_Somam_Os_Dois_Deltas_Uma_Unica_Vez()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverETokenAsync(client, "LOJA-AJUSTE", "Loja Ajuste", "PDV-AJUSTE", "Terminal Ajuste");
        var categoriaId = Guid.NewGuid();
        var produtoId = Guid.NewGuid();
        Autenticar(client, acesso.Token);
        var semeadura = await client.PostAsJsonAsync("/api/catalogo/semeadura", new
        {
            Categorias = new[] { new { Id = categoriaId, Name = "Bowls", IsActive = true } },
            Produtos = new[]
            {
                new
                {
                    Id = produtoId,
                    Name = "Açaí",
                    Sku = "ACAI-AJUSTE",
                    CategoryIds = new[] { categoriaId },
                    SalePrice = 10m,
                    StockQuantity = 0m,
                    UnitOfMeasure = "UN",
                    IsActive = true,
                    Ncm = "20079990",
                    Cfop = "5102",
                    Csosn = "102"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, semeadura.StatusCode);

        var operacaoId = Guid.NewGuid();
        var zeragemId = Guid.NewGuid();
        var manualId = Guid.NewGuid();
        var lote = new
        {
            MovimentacoesEstoque = new object[]
            {
                new
                {
                    Id = zeragemId,
                    ProductId = produtoId,
                    Type = "Adjustment",
                    Quantity = 5m,
                    PreviousQuantity = 0m,
                    ResultingQuantity = 5m,
                    Reason = "Zeragem de saldo negativo",
                    OperacaoId = operacaoId,
                    MovimentoManualId = manualId
                },
                new
                {
                    Id = manualId,
                    ProductId = produtoId,
                    Type = "Entry",
                    Quantity = 2m,
                    PreviousQuantity = 5m,
                    ResultingQuantity = 7m,
                    Reason = "Compra",
                    Observacao = "Nota 12",
                    OperacaoId = operacaoId
                }
            }
        };
        var resposta = await client.PostAsJsonAsync("/api/lotes", lote);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var repetido = await client.PostAsJsonAsync("/api/lotes", new
        {
            MovimentacoesEstoque = new object[]
            {
                new
                {
                    Id = zeragemId,
                    ProductId = produtoId,
                    Type = "Adjustment",
                    Quantity = 100m,
                    PreviousQuantity = 0m,
                    ResultingQuantity = 100m,
                    Reason = "Zeragem de saldo negativo",
                    OperacaoId = operacaoId,
                    MovimentoManualId = manualId
                },
                new
                {
                    Id = manualId,
                    ProductId = produtoId,
                    Type = "Entry",
                    Quantity = 100m,
                    PreviousQuantity = 100m,
                    ResultingQuantity = 200m,
                    Reason = "Compra",
                    Observacao = "Nota 12",
                    OperacaoId = operacaoId
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, repetido.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var saldo = await db.SaldosLoja.SingleAsync(item => item.ProductId == produtoId && item.LojaId == acesso.LojaId);
        Assert.Equal(7m, saldo.Quantity);
        var zeragem = await db.StockMovements.SingleAsync(item => item.Id == zeragemId);
        var manual = await db.StockMovements.SingleAsync(item => item.Id == manualId);
        Assert.Equal(manualId, zeragem.MovimentoManualId);
        Assert.Equal(operacaoId, zeragem.OperacaoId);
        Assert.Equal(operacaoId, manual.OperacaoId);
        Assert.Equal("Nota 12", manual.Observacao);
        Assert.Equal(100m, zeragem.Quantity);
        Assert.Equal(100m, manual.Quantity);
    }

    private static object Movimento(Guid id, Guid produtoId, decimal quantidade) => new
    {
        Id = id,
        ProductId = produtoId,
        Type = "Sale",
        Quantity = quantidade,
        PreviousQuantity = 10m,
        ResultingQuantity = 9m,
        Reason = "Venda"
    };

    [Fact]
    public async Task Lote_Sem_Token_De_Outra_Loja_Ou_Sem_Item_E_Recusado()
    {
        var client = _factory.CreateClient();
        var lojaA = await InscreverETokenAsync(client, "LOJA-B", "Loja B", "PDV-B", "Terminal B");
        var lojaB = await InscreverETokenAsync(client, "LOJA-C", "Loja C", "PDV-C", "Terminal C");
        var operadorId = Guid.NewGuid();

        var vendaSemToken = Guid.NewGuid();
        var semToken = new
        {
            Vendas = new[] { Venda(lojaA, vendaSemToken, operadorId, 10m, itens: true) }
        };
        var respostaSemToken = await client.PostAsJsonAsync("/api/lotes", semToken);
        Assert.Equal(HttpStatusCode.Unauthorized, respostaSemToken.StatusCode);

        Autenticar(client, lojaA.Token);
        var caixaRecusada = Guid.NewGuid();
        var vendaSemItem = Guid.NewGuid();
        var semItem = new
        {
            vendas = new[]
            {
                Venda(lojaA, vendaSemItem, operadorId, 10m, itens: false)
            },
            caixas = new[]
            {
                Caixa(lojaA, caixaRecusada, operadorId)
            }
        };
        var respostaSemItem = await client.PostAsJsonAsync("/api/lotes", semItem);
        Assert.Equal(HttpStatusCode.BadRequest, respostaSemItem.StatusCode);

        var vendaOutraLoja = Guid.NewGuid();
        var corpoOutraLoja = new
        {
            Vendas = new[] { Venda(lojaB, vendaOutraLoja, operadorId, 10m, itens: true) }
        };
        var respostaOutraLoja = await client.PostAsJsonAsync("/api/lotes", corpoOutraLoja);
        Assert.Equal(HttpStatusCode.BadRequest, respostaOutraLoja.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        Assert.False(await db.Sales.AnyAsync(item => item.Id == vendaSemToken));
        Assert.False(await db.Sales.AnyAsync(item => item.Id == vendaSemItem));
        Assert.False(await db.CashRegisters.AnyAsync(item => item.Id == caixaRecusada));
        Assert.False(await db.Sales.AnyAsync(item => item.Id == vendaOutraLoja));
    }

    [Fact]
    public async Task Documento_Fiscal_Sobe_Sem_A_Venda_E_O_Segundo_Envio_Substitui_O_Xml()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverETokenAsync(client, "LOJA-NFCE", "Loja NFCe", "PDV-NFCE", "Terminal NFCe");
        var outra = await InscreverETokenAsync(client, "LOJA-NFCE-B", "Loja NFCe B", "PDV-NFCE-B", "Terminal NFCe B");
        var documentoId = Guid.NewGuid();
        var vendaAindaNaoChegou = Guid.NewGuid();
        Autenticar(client, acesso.Token);

        var primeiro = await client.PostAsJsonAsync("/api/lotes", Documento(acesso, documentoId, vendaAindaNaoChegou, "<nfe>autorizada</nfe>", null));
        var segundo = await client.PostAsJsonAsync("/api/lotes", Documento(acesso, documentoId, vendaAindaNaoChegou, "<nfe>autorizada-de-novo</nfe>", "<evento>cancelado</evento>"));
        var outraLoja = await client.PostAsJsonAsync("/api/lotes", Documento(outra, Guid.NewGuid(), null, "<nfe>alheia</nfe>", null));

        Assert.Equal(HttpStatusCode.OK, primeiro.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segundo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, outraLoja.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var gravado = await db.DocumentosFiscais.SingleAsync(item => item.Id == documentoId);
        Assert.Equal("<nfe>autorizada-de-novo</nfe>", gravado.Xml);
        Assert.Equal("<evento>cancelado</evento>", gravado.XmlEvento);
        Assert.Equal(vendaAindaNaoChegou, gravado.SaleId);
        Assert.False(await db.Sales.AnyAsync(item => item.Id == vendaAindaNaoChegou));
        Assert.Equal(acesso.LojaId, db.Entry(gravado).Property<Guid>("StoreId").CurrentValue);
        Assert.Equal(acesso.TerminalId, db.Entry(gravado).Property<Guid>("TerminalId").CurrentValue);
    }

    private static object Documento(Acesso acesso, Guid documentoId, Guid? vendaId, string xml, string? xmlEvento)
    {
        return new
        {
            DocumentosFiscais = new[]
            {
                new
                {
                    Id = documentoId,
                    SaleId = vendaId,
                    StoreId = acesso.LojaId,
                    TerminalId = acesso.TerminalId,
                    Modelo = 65,
                    Serie = 1,
                    Numero = 12,
                    Chave = "35260100000000000000650010000000121000000012",
                    TipoEmissao = 1,
                    Status = "Autorizada",
                    Protocolo = "135260000000001",
                    Xml = xml,
                    XmlEvento = xmlEvento,
                    EmitidoEm = DateTime.UtcNow
                }
            }
        };
    }

    private async Task<Acesso> InscreverETokenAsync(
        HttpClient client,
        string codigoLoja,
        string nomeLoja,
        string codigoTerminal,
        string nomeTerminal)
    {
        using var inscricao = new HttpRequestMessage(HttpMethod.Post, "/api/inscricoes")
        {
            Content = JsonContent.Create(new InscricaoRequest(codigoLoja, nomeLoja, codigoTerminal, nomeTerminal))
        };
        inscricao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var respostaInscricao = await client.SendAsync(inscricao);
        Assert.Equal(HttpStatusCode.OK, respostaInscricao.StatusCode);
        var criada = await respostaInscricao.Content.ReadFromJsonAsync<InscricaoResponse>();
        Assert.NotNull(criada);
        Assert.False(string.IsNullOrWhiteSpace(criada.Segredo));

        var respostaToken = await client.PostAsJsonAsync(
            "/api/tokens",
            new TokenRequest(criada.TerminalId, criada.Segredo));
        Assert.Equal(HttpStatusCode.OK, respostaToken.StatusCode);
        var token = await respostaToken.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);

        return new Acesso(criada.LojaId, criada.TerminalId, token.AccessToken);
    }

    private static void Autenticar(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static object Lote(
        Acesso acesso,
        Guid vendaId,
        Guid itemId,
        Guid pagamentoId,
        Guid caixaId,
        Guid movimentoCaixaId,
        Guid estoqueId,
        Guid produtoId,
        Guid operadorId,
        decimal total)
    {
        return new
        {
            Vendas = new[]
            {
                new
                {
                    Id = vendaId,
                    CashRegisterId = caixaId,
                    TerminalId = acesso.TerminalId,
                    StoreId = acesso.LojaId,
                    OperatorId = operadorId,
                    Status = "Completed",
                    Origin = "Pos",
                    TicketNumber = $"T-{vendaId:N}"[..12],
                    Subtotal = total,
                    Total = total,
                    Itens = new[]
                    {
                        new
                        {
                            Id = itemId,
                            ProductId = produtoId,
                            ProductName = "Açaí",
                            ProductSku = "ACAI",
                            Quantity = 1m,
                            UnitPrice = total,
                            Subtotal = total
                        }
                    },
                    Pagamentos = new[]
                    {
                        new
                        {
                            Id = pagamentoId,
                            FormaPagamentoId = Guid.Parse("00000000-0000-4000-8000-000000000001"),
                            Descricao = "PIX",
                            Amount = total,
                            Status = "Confirmed"
                        }
                    }
                }
            },
            Caixas = new[]
            {
                Caixa(acesso, caixaId, operadorId)
            },
            MovimentacoesCaixa = new[]
            {
                new
                {
                    Id = movimentoCaixaId,
                    CashRegisterId = caixaId,
                    TerminalId = acesso.TerminalId,
                    OperatorId = operadorId,
                    Type = "Supply",
                    Amount = 5m,
                    Reason = "Troco"
                }
            },
            MovimentacoesEstoque = new[]
            {
                new
                {
                    Id = estoqueId,
                    ProductId = produtoId,
                    SaleId = vendaId,
                    OperatorId = operadorId,
                    Type = "Sale",
                    Quantity = -1m,
                    PreviousQuantity = 10m,
                    ResultingQuantity = 9m,
                    Reason = "Venda"
                }
            }
        };
    }

    private static object Venda(Acesso acesso, Guid vendaId, Guid operadorId, decimal total, bool itens)
    {
        return new
        {
            Id = vendaId,
            CashRegisterId = Guid.NewGuid(),
            TerminalId = acesso.TerminalId,
            StoreId = acesso.LojaId,
            OperatorId = operadorId,
            Status = "Completed",
            Origin = "Pos",
            TicketNumber = $"T-{vendaId:N}"[..12],
            Subtotal = total,
            Total = total,
            Itens = itens
                ? new[]
                {
                    new
                    {
                        Id = Guid.NewGuid(),
                        ProductId = Guid.NewGuid(),
                        ProductName = "Açaí",
                        ProductSku = "ACAI",
                        Quantity = 1m,
                        UnitPrice = total,
                        Subtotal = total
                    }
                }
                : Array.Empty<object>(),
            Pagamentos = Array.Empty<object>()
        };
    }

    private static object Caixa(Acesso acesso, Guid caixaId, Guid operadorId)
    {
        return new
        {
            Id = caixaId,
            TerminalId = acesso.TerminalId,
            StoreId = acesso.LojaId,
            OperatorId = operadorId,
            OpeningAmount = 100m,
            Status = "Open"
        };
    }

    private sealed record Acesso(Guid LojaId, Guid TerminalId, string Token);
}
