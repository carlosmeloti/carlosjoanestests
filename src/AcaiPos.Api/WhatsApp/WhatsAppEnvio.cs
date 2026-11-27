using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace AcaiPos.Api.WhatsApp;

public interface IWhatsAppEnvio
{
    Task EnviarTextoAsync(string phoneNumberId, string waId, string texto, CancellationToken cancellationToken);
    Task EnviarImagemAsync(string phoneNumberId, string waId, byte[] png, string legenda, CancellationToken cancellationToken);
}

public sealed class WhatsAppEnvio : IWhatsAppEnvio
{
    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _configuration;

    public WhatsAppEnvio(IHttpClientFactory http, IConfiguration configuration)
    {
        _http = http;
        _configuration = configuration;
    }

    public Task EnviarTextoAsync(string phoneNumberId, string waId, string texto, CancellationToken cancellationToken)
        => EnviarAsync(phoneNumberId, new
        {
            messaging_product = "whatsapp",
            to = waId,
            type = "text",
            text = new { body = texto }
        }, cancellationToken);

    public async Task EnviarImagemAsync(string phoneNumberId, string waId, byte[] png, string legenda, CancellationToken cancellationToken)
    {
        var token = _configuration["WhatsApp:Token"];
        if (string.IsNullOrWhiteSpace(token))
        {
            await EnviarTextoAsync(phoneNumberId, waId, legenda, cancellationToken);
            return;
        }

        var versao = _configuration["WhatsApp:GraphVersao"] ?? "v21.0";
        var cliente = _http.CreateClient(nameof(WhatsAppEnvio));
        using var conteudo = new MultipartFormDataContent();
        conteudo.Add(new StringContent("whatsapp"), "messaging_product");
        var arquivo = new ByteArrayContent(png);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        conteudo.Add(arquivo, "file", "pix.png");
        using var envio = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/{versao}/{phoneNumberId}/media")
        {
            Content = conteudo
        };
        envio.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await cliente.SendAsync(envio, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
        {
            await EnviarTextoAsync(phoneNumberId, waId, legenda, cancellationToken);
            return;
        }

        using var json = System.Text.Json.JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(cancellationToken));
        var media = json.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        if (string.IsNullOrWhiteSpace(media))
        {
            await EnviarTextoAsync(phoneNumberId, waId, legenda, cancellationToken);
            return;
        }

        await EnviarAsync(phoneNumberId, new
        {
            messaging_product = "whatsapp",
            to = waId,
            type = "image",
            image = new { id = media, caption = legenda }
        }, cancellationToken);
    }

    private async Task EnviarAsync(string phoneNumberId, object corpo, CancellationToken cancellationToken)
    {
        var token = _configuration["WhatsApp:Token"];
        if (string.IsNullOrWhiteSpace(token))
            return;
        var versao = _configuration["WhatsApp:GraphVersao"] ?? "v21.0";
        var cliente = _http.CreateClient(nameof(WhatsAppEnvio));
        using var envio = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/{versao}/{phoneNumberId}/messages")
        {
            Content = System.Net.Http.Json.JsonContent.Create(corpo)
        };
        envio.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await cliente.SendAsync(envio, cancellationToken);
    }
}

public static class WhatsAppAssinatura
{
    public static bool Confere(string segredo, string corpo, string? cabecalho)
    {
        if (string.IsNullOrEmpty(segredo) || string.IsNullOrEmpty(cabecalho) || !cabecalho.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
            return false;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(segredo));
        var hash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(corpo)));
        var recebido = cabecalho["sha256=".Length..];
        return string.Equals(hash, recebido, StringComparison.OrdinalIgnoreCase);
    }
}
