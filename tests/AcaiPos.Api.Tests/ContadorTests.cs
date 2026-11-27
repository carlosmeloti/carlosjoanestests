using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace AcaiPos.Api.Tests;

public class ContadorTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Certificado_Lista_A_Venda_Fiscal_E_Baixa_O_Xml_E_O_Zip()
    {
        var client = _factory.CreateClient();
        var cnpj = NovoCnpj();
        var acesso = await InscreverAsync(client);
        await DefinirCnpjAsync(client, acesso.LojaId, cnpj);

        var vendaId = Guid.NewGuid();
        var semNota = Guid.NewGuid();
        Autenticar(client, acesso.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Venda(acesso, vendaId, 18m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Venda(acesso, semNota, 9m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/lotes", Documento(acesso, vendaId, "<nfe>da-venda</nfe>"))).StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        var (certificado, rsa) = Certificado(cnpj);
        using (certificado)
        using (rsa)
        {
            var token = await EntrarAsync(client, cnpj, certificado, rsa);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var desde = DateTime.UtcNow.AddDays(-1).ToString("o");
        var ate = DateTime.UtcNow.AddDays(1).ToString("o");
        var lista = await client.GetFromJsonAsync<List<VendaResumo>>($"/api/contador/vendas?desde={Uri.EscapeDataString(desde)}&ate={Uri.EscapeDataString(ate)}");
        Assert.NotNull(lista);
        Assert.Single(lista);
        Assert.Equal(vendaId, lista[0].Id);
        Assert.Equal(18m, lista[0].Total);

        var detalhe = await client.GetFromJsonAsync<VendaDetalhe>($"/api/contador/vendas/{vendaId}");
        Assert.NotNull(detalhe);
        Assert.Single(detalhe.Itens);
        Assert.Equal("Açaí", detalhe.Itens[0].Nome);

        var xml = await client.GetAsync($"/api/contador/vendas/{vendaId}/xml");
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Equal("<nfe>da-venda</nfe>", await xml.Content.ReadAsStringAsync());

        var zip = await client.GetAsync($"/api/contador/xml.zip?desde={Uri.EscapeDataString(desde)}&ate={Uri.EscapeDataString(ate)}");
        Assert.Equal(HttpStatusCode.OK, zip.StatusCode);
        using var arquivo = new ZipArchive(await zip.Content.ReadAsStreamAsync());
        Assert.Single(arquivo.Entries);
    }

    [Fact]
    public async Task Assinatura_Errada_Nao_Entra()
    {
        var client = _factory.CreateClient();
        var cnpj = NovoCnpj();
        var acesso = await InscreverAsync(client);
        await DefinirCnpjAsync(client, acesso.LojaId, cnpj);
        var (certificado, rsa) = Certificado(cnpj);
        using (certificado)
        using (rsa)
        {
            var desafio = await client.PostAsJsonAsync("/api/contador/desafios", new { cnpj });
            var nonce = (await desafio.Content.ReadFromJsonAsync<Desafio>())!.Nonce;
            var resposta = await client.PostAsJsonAsync("/api/contador/sessoes", new
            {
                cnpj,
                certificado = Convert.ToBase64String(certificado.Export(X509ContentType.Cert)),
                nonce,
                assinatura = Convert.ToBase64String(Encoding.UTF8.GetBytes("nao-e-assinatura"))
            });
            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        }
    }

    private async Task<string> EntrarAsync(HttpClient client, string cnpj, X509Certificate2 certificado, RSA rsa)
    {
        var desafio = await client.PostAsJsonAsync("/api/contador/desafios", new { cnpj });
        Assert.Equal(HttpStatusCode.OK, desafio.StatusCode);
        var nonce = (await desafio.Content.ReadFromJsonAsync<Desafio>())!.Nonce;
        var assinatura = rsa.SignData(Encoding.UTF8.GetBytes(nonce), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var sessao = await client.PostAsJsonAsync("/api/contador/sessoes", new
        {
            cnpj,
            certificado = Convert.ToBase64String(certificado.Export(X509ContentType.Cert)),
            nonce,
            assinatura = Convert.ToBase64String(assinatura)
        });
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        return (await sessao.Content.ReadFromJsonAsync<Sessao>())!.AccessToken;
    }

    private static async Task DefinirCnpjAsync(HttpClient client, Guid lojaId, string cnpj)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Put, $"/api/contador/lojas/{lojaId}/cnpj")
        {
            Content = JsonContent.Create(new { cnpj })
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task<Acesso> InscreverAsync(HttpClient client)
    {
        var codigo = "LOJA-" + Guid.NewGuid().ToString("N")[..8];
        using var inscricao = new HttpRequestMessage(HttpMethod.Post, "/api/inscricoes")
        {
            Content = JsonContent.Create(new
            {
                codigoLoja = codigo,
                nomeLoja = "Loja Contador",
                codigoTerminal = "PDV-" + codigo,
                nomeTerminal = "Caixa"
            })
        };
        inscricao.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(inscricao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<Inscricao>();
        Assert.NotNull(criada);
        var token = await client.PostAsJsonAsync("/api/tokens", new { terminalId = criada.TerminalId, segredo = criada.Segredo });
        Assert.Equal(HttpStatusCode.OK, token.StatusCode);
        var corpo = await token.Content.ReadFromJsonAsync<Token>();
        return new Acesso(criada.LojaId, criada.TerminalId, corpo!.AccessToken);
    }

    private static void Autenticar(HttpClient client, string token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static object Venda(Acesso acesso, Guid vendaId, decimal total)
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
                    OperatorId = Guid.NewGuid(),
                    SoldAt = DateTime.UtcNow,
                    Status = "Completed",
                    Origin = "Pos",
                    TicketNumber = $"T-{vendaId:N}"[..12],
                    Subtotal = total,
                    Total = total,
                    Itens = new[]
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
                    },
                    Pagamentos = new[]
                    {
                        new
                        {
                            Id = Guid.NewGuid(),
                            FormaPagamentoId = Guid.Parse("00000000-0000-4000-8000-000000000001"),
                            Descricao = "PIX",
                            Amount = total,
                            Status = "Confirmed"
                        }
                    }
                }
            }
        };

    private static object Documento(Acesso acesso, Guid vendaId, string xml)
        => new
        {
            DocumentosFiscais = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    SaleId = vendaId,
                    StoreId = acesso.LojaId,
                    TerminalId = acesso.TerminalId,
                    Modelo = 65,
                    Serie = 1,
                    Numero = Random.Shared.Next(1, 99999),
                    Chave = "35260100000000000000650010000000121000000012",
                    TipoEmissao = 1,
                    Status = "Autorizada",
                    Xml = xml,
                    EmitidoEm = DateTime.UtcNow
                }
            }
        };

    private static (X509Certificate2 Certificado, RSA Chave) Certificado(string cnpj)
    {
        var rsa = RSA.Create(2048);
        var pedido = new CertificateRequest($"CN=LOJA TESTE:{cnpj}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var certificado = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return (certificado, rsa);
    }

    private static string NovoCnpj()
    {
        var base12 = Random.Shared.Next(10000000, 99999999).ToString() + "0001";
        var primeiro = Digito(base12);
        var segundo = Digito(base12 + primeiro);
        return base12 + primeiro + segundo;
    }

    private static char Digito(string digitos)
    {
        var soma = 0;
        var peso = digitos.Length - 7;
        foreach (var caractere in digitos)
        {
            soma += (caractere - '0') * peso;
            peso = peso == 2 ? 9 : peso - 1;
        }

        var resto = soma % 11;
        return (char)('0' + (resto < 2 ? 0 : 11 - resto));
    }

    private sealed record Acesso(Guid LojaId, Guid TerminalId, string Token);
    private sealed record Inscricao(Guid LojaId, Guid TerminalId, string Segredo);
    private sealed record Token(string AccessToken);
    private sealed record Desafio(string Nonce);
    private sealed record Sessao(string AccessToken);
    private sealed record VendaResumo(Guid Id, decimal Total);
    private sealed record ItemDetalhe(string Nome);
    private sealed record VendaDetalhe(IReadOnlyList<ItemDetalhe> Itens);
}
