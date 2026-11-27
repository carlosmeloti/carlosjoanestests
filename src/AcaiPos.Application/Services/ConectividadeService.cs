using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Domain.Common;

namespace AcaiPos.Application.Services;

public sealed class EnderecoCep
{
    [JsonPropertyName("cep")]
    public string? Cep { get; set; }

    [JsonPropertyName("logradouro")]
    public string? Logradouro { get; set; }

    [JsonPropertyName("complemento")]
    public string? Complemento { get; set; }

    [JsonPropertyName("bairro")]
    public string? Bairro { get; set; }

    [JsonPropertyName("localidade")]
    public string? Localidade { get; set; }

    [JsonPropertyName("uf")]
    public string? Uf { get; set; }

    [JsonPropertyName("ibge")]
    public string? Ibge { get; set; }

    public void Aplicar(
        Action<string>? logradouro = null,
        Action<string>? complemento = null,
        Action<string>? bairro = null,
        Action<string>? localidade = null,
        Action<string>? uf = null,
        Action<int>? ibge = null)
    {
        Definir(logradouro, Logradouro);
        Definir(complemento, Complemento);
        Definir(bairro, Bairro);
        Definir(localidade, Localidade);
        Definir(uf, Uf?.Trim().ToUpperInvariant());
        if (ibge is not null && int.TryParse(Ibge, out var codigo))
            ibge(codigo);
    }

    private static void Definir(Action<string>? destino, string? valor)
    {
        if (destino is not null && !string.IsNullOrWhiteSpace(valor))
            destino(valor.Trim());
    }
}

public sealed class ConectividadeService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public async Task<EnderecoCep?> PesquisaEnderecoPorCep(string cep)
    {
        var digitos = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length != 8)
            throw new DomainException("Informe o CEP com 8 dígitos.");

        using var pedido = new HttpRequestMessage(HttpMethod.Get, "http://opencep.com/v1/" + digitos);
        HttpResponseMessage resposta;
        try
        {
            resposta = await Http.SendAsync(pedido).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            throw new DomainException("Não foi possível consultar o CEP.");
        }
        catch (TaskCanceledException)
        {
            throw new DomainException("Não foi possível consultar o CEP.");
        }

        using (resposta)
        {
            if (resposta.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (!resposta.IsSuccessStatusCode)
                throw new DomainException("Não foi possível consultar o CEP.");

            var corpo = await resposta.Content.ReadAsStringAsync().ConfigureAwait(false);
            var endereco = JsonSerializer.Deserialize<EnderecoCep>(corpo, Json);
            if (endereco is null || string.IsNullOrWhiteSpace(endereco.Localidade))
                return null;
            return endereco;
        }
    }
}
