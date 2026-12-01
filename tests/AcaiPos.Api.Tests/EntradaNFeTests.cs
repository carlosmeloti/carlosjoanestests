using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Domain.Fiscal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Api.Tests;

public class EntradaNFeTests : IDisposable
{
    private const string CnpjLoja = "11444777000161";
    private const string CnpjFornecedor = "12345678000195";
    private const string Ean = "7891000315507";

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Previa_Casa_Pelo_Codigo_De_Barras_E_A_Confirmacao_Soma_O_Saldo()
    {
        var ambiente = await PrepararAsync();
        var previa = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe/previa", new { xml = Xml(Ean) });
        var corpo = await previa.Content.ReadFromJsonAsync<PreviaEntradaResposta>();

        Assert.Equal(HttpStatusCode.OK, previa.StatusCode);
        Assert.NotNull(corpo);
        Assert.Equal("Aguardando", corpo.Situacao);
        Assert.True(corpo.PodeConfirmar);
        Assert.Equal("123", corpo.Numero);
        Assert.Equal(100m, corpo.Total);
        var item = Assert.Single(corpo.Itens);
        Assert.Equal("Encontrado", item.Situacao);
        Assert.Equal(ambiente.ProdutoId, item.ProductId);
        Assert.False(corpo.FornecedorCadastrado);
        Assert.Equal("Fornecedor de Açaí", corpo.Emitente.Nome);

        var confirmacao = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(Xml(Ean), item.ProductId, receber: true, preco: null, atualizarPreco: false));
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var produto = await db.Products.SingleAsync(candidato => candidato.Id == ambiente.ProdutoId);
        var saldo = await db.SaldosLoja.SingleAsync(candidato => candidato.ProductId == ambiente.ProdutoId && candidato.LojaId == ambiente.LojaId);
        var preco = await db.PrecosLoja.SingleAsync(candidato => candidato.ProductId == ambiente.ProdutoId && candidato.LojaId == ambiente.LojaId);
        Assert.Equal("Açaí na tigela", produto.Name);
        Assert.Equal("102", produto.Csosn);
        Assert.Equal(6m, saldo.Quantity);
        Assert.Equal(12.50m, preco.CostPrice);
        Assert.Equal(18m, preco.SalePrice);

        var repetida = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(Xml(Ean), item.ProductId, true, null, false));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);

        var deNovo = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe/previa", new { xml = Xml(Ean) });
        var depois = await deNovo.Content.ReadFromJsonAsync<PreviaEntradaResposta>();
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);
        Assert.NotNull(depois);
        Assert.True(depois.FornecedorCadastrado);
    }

    [Fact]
    public async Task Confirmacao_Cria_Produto_Novo_E_O_Cancelamento_Desfaz()
    {
        var ambiente = await PrepararAsync(comProduto: false);
        var xml = Xml("SEM GTIN", codigo: "NOVO-1", descricao: "Granola crocante");
        var confirmacao = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(xml, null, true, 15m, true, "Granola crocante", "NOVO-1"));
        var criada = await confirmacao.Content.ReadFromJsonAsync<ConfirmacaoEntradaResposta>();

        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);
        Assert.NotNull(criada);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var produto = await db.Products.SingleAsync(candidato => candidato.Name == "Granola crocante");
            Assert.Null(produto.Barcode);
            Assert.Equal(0, (await db.Empresas.SingleAsync()).ProximoEan13);
            Assert.Equal("5102", produto.Cfop);
            Assert.Equal("102", produto.Csosn);
            Assert.Equal("20079990", produto.Ncm);
            var saldo = await db.SaldosLoja.SingleAsync(candidato => candidato.ProductId == produto.Id && candidato.LojaId == ambiente.LojaId);
            Assert.Equal(4m, saldo.Quantity);
        }

        var cancelamento = await ambiente.Client.PostAsync($"/api/entradas-nfe/{criada.EntradaId}/cancelamento", null);
        Assert.Equal(HttpStatusCode.OK, cancelamento.StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var produto = await db.Products.SingleAsync(candidato => candidato.Name == "Granola crocante");
            Assert.NotNull(produto.DeletedAt);
            var entrada = await db.EntradasNFe.SingleAsync();
            Assert.Equal(SituacaoEntradaNFe.Estornada, entrada.Situacao);
            Assert.Null(entrada.ChaveAtiva);
            var saldo = await db.SaldosLoja.SingleAsync(candidato => candidato.ProductId == produto.Id && candidato.LojaId == ambiente.LojaId);
            Assert.Equal(0m, saldo.Quantity);
        }

        var deNovo = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(xml, null, true, 15m, true, "Granola crocante", "NOVO-1"));
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);
    }

    [Fact]
    public async Task Confirmacao_Sem_Gtin_Grava_O_Ean_Padrao_Da_Loja()
    {
        var ambiente = await PrepararAsync(comProduto: false);
        var fiscal = await ambiente.Client.GetFromJsonAsync<FiscalGestao>("/api/gestao/fiscal");
        Assert.NotNull(fiscal);
        Assert.Equal(13, fiscal.EanPadrao);
        fiscal.EanPadrao = 8;
        Assert.Equal(HttpStatusCode.OK, (await ambiente.Client.PutAsJsonAsync("/api/gestao/fiscal", fiscal)).StatusCode);

        var xml = Xml("SEM GTIN", codigo: "NOVO-EAN", descricao: "Barra de cereal");
        var confirmacao = await ambiente.Client.PostAsJsonAsync(
            "/api/entradas-nfe",
            Confirmacao(xml, null, true, 15m, true, "Barra de cereal", "NOVO-EAN", gerarEan: true));
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var produto = await db.Products.SingleAsync(candidato => candidato.Name == "Barra de cereal");
        Assert.True(GeradorEan.EhInterno(produto.Barcode));
        Assert.Equal(8, produto.Barcode!.Length);
        Assert.Equal(1, (await db.Empresas.SingleAsync()).ProximoEan8);
    }

    [Fact]
    public async Task Confirmacao_De_Produto_Vinculado_Nao_Gera_Ean()
    {
        var ambiente = await PrepararAsync();
        var confirmacao = await ambiente.Client.PostAsJsonAsync(
            "/api/entradas-nfe",
            Confirmacao(Xml("SEM GTIN"), ambiente.ProdutoId, true, null, false, gerarEan: true));
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var produto = await db.Products.SingleAsync(candidato => candidato.Id == ambiente.ProdutoId);
        Assert.Equal(Ean, produto.Barcode);
        Assert.Equal(0, (await db.Empresas.SingleAsync()).ProximoEan13);
    }

    [Fact]
    public async Task Confirmacao_Preserva_Gtin_Do_Xml_E_Codigo_Digitado()
    {
        var ambiente = await PrepararAsync(comProduto: false);
        var comGtin = Xml(Ean, codigo: "NOVO-GTIN", descricao: "Tigela pronta", nota: 124);
        var criada = await ambiente.Client.PostAsJsonAsync(
            "/api/entradas-nfe",
            Confirmacao(comGtin, null, true, 15m, true, "Tigela pronta", "NOVO-GTIN", gerarEan: true));
        Assert.Equal(HttpStatusCode.OK, criada.StatusCode);

        var digitado = Xml("SEM GTIN", codigo: "NOVO-DIG", descricao: "Granola manual", nota: 125);
        var manual = await ambiente.Client.PostAsJsonAsync(
            "/api/entradas-nfe",
            Confirmacao(digitado, null, true, 9m, true, "Granola manual", "NOVO-DIG", gerarEan: true, codigoBarras: "4006381333931"));
        Assert.Equal(HttpStatusCode.OK, manual.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
        var preservado = await db.Products.SingleAsync(candidato => candidato.Name == "Tigela pronta");
        var informado = await db.Products.SingleAsync(candidato => candidato.Name == "Granola manual");
        Assert.Equal(Ean, preservado.Barcode);
        Assert.Equal("4006381333931", informado.Barcode);
        Assert.Equal(0, (await db.Empresas.SingleAsync()).ProximoEan13);
    }

    [Fact]
    public async Task Cancelamento_Com_Movimento_Posterior_Mantem_O_Produto_E_Restaura_O_Custo()
    {
        var ambiente = await PrepararAsync();
        var confirmacao = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(Xml(Ean), ambiente.ProdutoId, true, null, false));
        var criada = await confirmacao.Content.ReadFromJsonAsync<ConfirmacaoEntradaResposta>();
        Assert.NotNull(criada);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CentralDbContext>();
            var produto = await db.Products.SingleAsync(candidato => candidato.Id == ambiente.ProdutoId);
            db.StockMovements.Add(StockMovement.Create(produto, StockMovementType.Entry, 1, "Ajuste posterior"));
            await db.SaveChangesAsync();
        }

        var cancelamento = await ambiente.Client.PostAsync($"/api/entradas-nfe/{criada.EntradaId}/cancelamento", null);
        Assert.Equal(HttpStatusCode.OK, cancelamento.StatusCode);

        await using var leitura = _factory.Services.CreateAsyncScope();
        var banco = leitura.ServiceProvider.GetRequiredService<CentralDbContext>();
        var mantido = await banco.Products.SingleAsync(candidato => candidato.Id == ambiente.ProdutoId);
        var preco = await banco.PrecosLoja.SingleAsync(candidato => candidato.ProductId == ambiente.ProdutoId && candidato.LojaId == ambiente.LojaId);
        var saldo = await banco.SaldosLoja.SingleAsync(candidato => candidato.ProductId == ambiente.ProdutoId && candidato.LojaId == ambiente.LojaId);
        Assert.Null(mantido.DeletedAt);
        Assert.Equal(8m, preco.CostPrice);
        Assert.Equal(18m, preco.SalePrice);
        Assert.Equal(2m, saldo.Quantity);
    }

    [Fact]
    public async Task Destinatario_De_Outra_Empresa_Nao_Confirma_E_Loja_Sem_Cnpj_Recusa_A_Previa()
    {
        var ambiente = await PrepararAsync();
        var previa = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe/previa", new { xml = Xml(Ean, destinatario: CnpjFornecedor) });
        var corpo = await previa.Content.ReadFromJsonAsync<PreviaEntradaResposta>();
        Assert.Equal(HttpStatusCode.OK, previa.StatusCode);
        Assert.NotNull(corpo);
        Assert.Equal("DestinatarioDiferente", corpo.Situacao);
        Assert.False(corpo.PodeConfirmar);

        var confirmacao = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe", Confirmacao(Xml(Ean, destinatario: CnpjFornecedor), ambiente.ProdutoId, true, null, false));
        Assert.Equal(HttpStatusCode.BadRequest, confirmacao.StatusCode);
    }

    [Fact]
    public async Task Loja_Sem_Cnpj_Recusa_A_Previa()
    {
        var ambiente = await PrepararAsync(comCnpj: false);
        var recusa = await ambiente.Client.PostAsJsonAsync("/api/entradas-nfe/previa", new { xml = Xml(Ean) });
        Assert.Equal(HttpStatusCode.BadRequest, recusa.StatusCode);
        Assert.Contains("CNPJ", await recusa.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Terminal_Nao_Lanca_Entrada()
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-NFE-TERMINAL", "PDV-NFE-TERMINAL");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", acesso.Token);
        var previa = await client.PostAsJsonAsync("/api/entradas-nfe/previa", new { xml = Xml(Ean) });
        Assert.Equal(HttpStatusCode.Forbidden, previa.StatusCode);
    }

    private async Task<Ambiente> PrepararAsync(bool comProduto = true, bool comCnpj = true)
    {
        var client = _factory.CreateClient();
        var acesso = await InscreverAsync(client, "LOJA-NFE-" + Guid.NewGuid().ToString("N")[..8], "PDV-NFE");
        await BootstrapAsync(client, acesso.LojaId);
        if (comCnpj)
            await DefinirCnpjAsync(client, acesso.LojaId);
        var categoriaId = Guid.NewGuid();
        await EnviarAsync(client, HttpMethod.Post, "/api/catalogo/categorias", new
        {
            Id = categoriaId,
            LojaId = acesso.LojaId,
            Name = "Geral",
            IsDefault = true,
            IsActive = true
        });
        Guid? produtoId = null;
        if (comProduto)
        {
            produtoId = Guid.NewGuid();
            await EnviarAsync(client, HttpMethod.Post, "/api/catalogo/produtos", new
            {
                Id = produtoId,
                LojaId = acesso.LojaId,
                Name = "Açaí na tigela",
                Sku = "ACAI",
                CategoryIds = new[] { categoriaId },
                SalePrice = 18m,
                CostPrice = 8m,
                StockQuantity = 2m,
                Barcode = Ean,
                UnitOfMeasure = "UN",
                IsActive = true,
                Ncm = "20079990",
                Cfop = "5102",
                Csosn = "102"
            });
        }

        var sessao = await client.PostAsJsonAsync("/api/sessoes", new SessaoPedido("admin-nfe", "senha-admin"));
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        var token = await sessao.Content.ReadFromJsonAsync<SessaoResponse>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return new Ambiente(client, acesso.LojaId, produtoId ?? Guid.Empty);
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
        var criada = await resposta.Content.ReadFromJsonAsync<InscricaoResponse>();
        Assert.NotNull(criada);
        var tokenResposta = await client.PostAsJsonAsync("/api/tokens", new TokenRequest(criada.TerminalId, criada.Segredo));
        var token = await tokenResposta.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        return new Acesso(criada.LojaId, token.AccessToken);
    }

    private static async Task BootstrapAsync(HttpClient client, Guid lojaId)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/inicial")
        {
            Content = JsonContent.Create(new UsuarioInicialRequest(lojaId, "Administrador", "admin-nfe", "senha-admin", "1234"))
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static async Task DefinirCnpjAsync(HttpClient client, Guid lojaId)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Put, $"/api/contador/lojas/{lojaId}/cnpj")
        {
            Content = JsonContent.Create(new CnpjLojaPedido(CnpjLoja))
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static async Task EnviarAsync(HttpClient client, HttpMethod metodo, string caminho, object corpo)
    {
        using var pedido = new HttpRequestMessage(metodo, caminho) { Content = JsonContent.Create(corpo) };
        pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static object Confirmacao(
        string xml,
        Guid? produtoId,
        bool receber,
        decimal? preco,
        bool atualizarPreco,
        string? nome = null,
        string? referencia = null,
        bool gerarEan = false,
        string? codigoBarras = null)
        => new
        {
            xml,
            gerarEanSemGtin = gerarEan,
            itens = new[]
            {
                new
                {
                    numero = 1,
                    receber,
                    quantidade = 4m,
                    custoUnitario = 12.50m,
                    precoVenda = preco,
                    atualizarPreco,
                    atualizarCusto = true,
                    productId = produtoId,
                    nome,
                    unidade = "UN",
                    codigoBarras,
                    ncm = "20079990",
                    cest = "1700100",
                    origem = 0,
                    referencia
                }
            }
        };

    private static string Xml(string ean, string codigo = "FORN-1", string descricao = "Açaí na tigela", string? destinatario = null, int nota = 123)
        => $"""
            <nfeProc>
              <NFe>
                <infNFe Id="NFe3526061234567800019555001000000{nota:000}1234567890">
                  <ide>
                    <mod>55</mod>
                    <serie>1</serie>
                    <nNF>{nota}</nNF>
                    <cNF>99999999</cNF>
                    <dhEmi>2026-06-15T10:30:00-03:00</dhEmi>
                  </ide>
                  <emit>
                    <CNPJ>{CnpjFornecedor}</CNPJ>
                    <xNome>Fornecedor de Açaí</xNome>
                    <enderEmit><xLgr>Rua do Porto</xLgr><nro>10</nro><xMun>Santos</xMun><UF>SP</UF></enderEmit>
                  </emit>
                  <dest>
                    <CNPJ>{destinatario ?? CnpjLoja}</CNPJ>
                    <xNome>Loja Centro</xNome>
                  </dest>
                  <det nItem="1">
                    <prod>
                      <cProd>{codigo}</cProd>
                      <cEAN>{ean}</cEAN>
                      <xProd>{descricao}</xProd>
                      <NCM>20079990</NCM>
                      <CEST>1700100</CEST>
                      <uCom>UN</uCom>
                      <qCom>4.0000</qCom>
                      <vUnCom>12.50</vUnCom>
                      <vProd>50.00</vProd>
                    </prod>
                    <imposto>
                      <ICMS><ICMS00><orig>0</orig><CST>00</CST><vBC>50.00</vBC><pICMS>18.00</pICMS><vICMS>9.00</vICMS></ICMS00></ICMS>
                    </imposto>
                  </det>
                  <total><ICMSTot><vNF>100.00</vNF></ICMSTot></total>
                  <pag><detPag><vPag>999.99</vPag></detPag></pag>
                </infNFe>
              </NFe>
            </nfeProc>
            """;

    private sealed record Acesso(Guid LojaId, string Token);

    private sealed record Ambiente(HttpClient Client, Guid LojaId, Guid ProdutoId);
}
