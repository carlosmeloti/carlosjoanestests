using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AcaiPos.Management.Services;

public sealed class ApiGestao
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<SessaoRemota> EntrarAsync(string endereco, string username, string senha, CancellationToken cancellationToken = default)
    {
        using var resposta = await _http.PostAsJsonAsync(
            endereco.Trim().TrimEnd('/') + "/api/sessoes",
            new { username, senha },
            Json,
            cancellationToken);
        if (resposta.IsSuccessStatusCode)
        {
            var sessao = await resposta.Content.ReadFromJsonAsync<SessaoRemota>(Json, cancellationToken);
            return sessao ?? throw new InvalidOperationException("A API não devolveu a sessão.");
        }

        throw new InvalidOperationException(await MensagemAsync(resposta, "Usuário ou senha inválidos.", cancellationToken));
    }

    public async Task<IReadOnlyList<UsuarioGestaoItem>> ListarAsync(SessaoAtual sessao, CancellationToken cancellationToken = default)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, sessao.EnderecoApi + "/api/usuarios");
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "Não foi possível listar os usuários.", cancellationToken));

        var corpo = await resposta.Content.ReadFromJsonAsync<UsuariosGestao>(Json, cancellationToken);
        return corpo?.Usuarios ?? [];
    }

    public async Task SalvarAsync(
        SessaoAtual sessao,
        Guid? id,
        string nome,
        string username,
        string papel,
        string? pin,
        string? senha,
        bool ativo,
        CancellationToken cancellationToken = default)
    {
        var corpo = new
        {
            nome,
            username,
            papel,
            pin = string.IsNullOrWhiteSpace(pin) ? null : pin,
            senha = string.IsNullOrWhiteSpace(senha) ? null : senha,
            isActive = ativo
        };
        using var pedido = new HttpRequestMessage(
            id is null ? HttpMethod.Post : HttpMethod.Put,
            sessao.EnderecoApi + (id is null ? "/api/usuarios" : "/api/usuarios/" + id))
        {
            Content = JsonContent.Create(corpo, options: Json)
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "Não foi possível gravar o usuário.", cancellationToken));
    }

    private static async Task<string> MensagemAsync(HttpResponseMessage resposta, string fallback, CancellationToken cancellationToken)
    {
        if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
            return "Muitas tentativas. Espere um minuto.";

        try
        {
            var erro = await resposta.Content.ReadFromJsonAsync<ErroApi>(Json, cancellationToken);
            if (!string.IsNullOrWhiteSpace(erro?.Mensagem))
                return erro.Mensagem;
        }
        catch (JsonException)
        {
        }

        return resposta.StatusCode == HttpStatusCode.Unauthorized
            ? "Usuário ou senha inválidos."
            : fallback;
    }

    private sealed class ErroApi
    {
        public string? Mensagem { get; set; }
    }
}
