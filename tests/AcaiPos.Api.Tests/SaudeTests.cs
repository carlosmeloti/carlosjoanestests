using System.Net;
using System.Net.Http.Json;

namespace AcaiPos.Api.Tests;

public class SaudeTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Consulta_Exige_A_Chave_Admin_E_Responde_Online()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/saude")).StatusCode);

        using var errada = new HttpRequestMessage(HttpMethod.Get, "/api/saude");
        errada.Headers.Add("X-Chave-Admin", "outra-chave");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(errada)).StatusCode);

        using var certa = new HttpRequestMessage(HttpMethod.Get, "/api/saude");
        certa.Headers.Add("X-Chave-Admin", "chave-admin-teste");
        var resposta = await client.SendAsync(certa);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadFromJsonAsync<RespostaSaude>();
        Assert.True(corpo!.Online);
    }

    private sealed record RespostaSaude(bool Online);
}
