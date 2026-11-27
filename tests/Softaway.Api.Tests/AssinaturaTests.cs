using System.Net;
using System.Net.Http.Json;

namespace Softaway.Api.Tests;

public class AssinaturaTests : IClassFixture<ApiFactory>
{
    private const string Cnpj = "11444777000161";
    private readonly ApiFactory _factory;

    public AssinaturaTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Cnpj_Valido_Devolve_O_Endereco_Da_Api_Do_Cliente()
    {
        var client = _factory.CreateClient();
        await GravarAsync(client, Cnpj, "Açaí do Centro", "https://loja.exemplo/api", ativa: true, validaAte: null);

        var resposta = await client.GetAsync($"/api/assinaturas/{Cnpj}");
        var corpo = await resposta.Content.ReadFromJsonAsync<AssinaturaResposta>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.NotNull(corpo);
        Assert.Equal("https://loja.exemplo/api", corpo.EnderecoApi);
        Assert.Equal("Açaí do Centro", corpo.Nome);
    }

    [Fact]
    public async Task Assinatura_Vencida_Ou_Inexistente_Nao_Devolve_Endereco()
    {
        var client = _factory.CreateClient();
        await GravarAsync(client, Cnpj, "Açaí do Centro", "https://loja.exemplo", ativa: true, validaAte: DateTime.UtcNow.AddDays(-1));

        var vencida = await client.GetAsync($"/api/assinaturas/{Cnpj}");
        var inexistente = await client.GetAsync("/api/assinaturas/00000000000000");

        Assert.Equal(HttpStatusCode.NotFound, vencida.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Pedido_Com_Certificado_E_Recusado()
    {
        var client = _factory.CreateClient();
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/assinaturas")
        {
            Content = JsonContent.Create(new
            {
                cnpj = Cnpj,
                nome = "Açaí",
                enderecoApi = "https://loja.exemplo",
                pfx = "arquivo-secreto",
                senha = "1234"
            })
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-softaway-teste");

        var resposta = await client.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    private static async Task GravarAsync(HttpClient client, string cnpj, string nome, string endereco, bool ativa, DateTime? validaAte)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/assinaturas")
        {
            Content = JsonContent.Create(new
            {
                cnpj,
                nome,
                enderecoApi = endereco,
                validaAte,
                ativa
            })
        };
        pedido.Headers.Add("X-Chave-Admin", "chave-softaway-teste");
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private sealed record AssinaturaResposta(string Cnpj, string Nome, string EnderecoApi);
}
