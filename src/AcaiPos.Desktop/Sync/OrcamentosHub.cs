using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using AcaiPos.Application.Sync;

namespace AcaiPos.Desktop.Sync;

public sealed class OrcamentosHub
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<IReadOnlyList<OrcamentoRemoto>> AbertosAsync(
        string endereco,
        DateTime de,
        DateTime ate,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = Normalizar(endereco);
        var consulta = $"{baseUrl}/api/orcamentos?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}";
        var lista = await _http.GetFromJsonAsync<List<OrcamentoRemoto>>(
            consulta,
            JsonLote.Opcoes,
            cancellationToken);
        return lista ?? [];
    }

    public async Task AssumirAsync(string endereco, Guid id, CancellationToken cancellationToken = default)
    {
        var baseUrl = Normalizar(endereco);
        using var resposta = await _http.PostAsync($"{baseUrl}/api/orcamentos/{id}/assumir", null, cancellationToken);
        if (resposta.IsSuccessStatusCode)
            return;

        var mensagem = await LerAsync(resposta, cancellationToken);
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(mensagem) ? "Orçamento não assumido." : mensagem);
    }

    public Task LiberarAsync(string endereco, Guid id, CancellationToken cancellationToken = default)
        => PostarAsync(endereco, id, "liberar", "Orçamento não liberado.", cancellationToken);

    public Task EfetivarAsync(string endereco, Guid id, CancellationToken cancellationToken = default)
        => PostarAsync(endereco, id, "efetivar", "Orçamento não efetivado.", cancellationToken);

    private async Task PostarAsync(
        string endereco,
        Guid id,
        string acao,
        string fallback,
        CancellationToken cancellationToken)
    {
        var baseUrl = Normalizar(endereco);
        using var resposta = await _http.PostAsync($"{baseUrl}/api/orcamentos/{id}/{acao}", null, cancellationToken);
        if (resposta.IsSuccessStatusCode)
            return;

        var mensagem = await LerAsync(resposta, cancellationToken);
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(mensagem) ? fallback : mensagem);
    }

    private static string Normalizar(string endereco)
    {
        if (string.IsNullOrWhiteSpace(endereco))
            throw new InvalidOperationException("Grave o endereço do hub nas configurações.");

        if (!Uri.TryCreate(endereco.Trim(), UriKind.Absolute, out var uri))
            throw new InvalidOperationException("Endereço do hub é inválido.");

        return uri.ToString().TrimEnd('/');
    }

    private static async Task<string> LerAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        try
        {
            using var documento = await JsonDocument.ParseAsync(
                await resposta.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            if (documento.RootElement.TryGetProperty("mensagem", out var mensagem))
                return mensagem.GetString() ?? string.Empty;
        }
        catch (JsonException)
        {
        }

        return string.Empty;
    }
}

public sealed class OrcamentoLinha
{
    public OrcamentoLinha(OrcamentoRemoto origem)
    {
        Origem = origem;
        Rotulo = string.IsNullOrWhiteSpace(origem.ClienteNome) ? "Sem cliente" : origem.ClienteNome;
        if (!string.IsNullOrWhiteSpace(origem.VendedorNome))
            Rotulo += " · " + origem.VendedorNome;
        if (!string.IsNullOrWhiteSpace(origem.FormaPagamentoDescricao))
            Rotulo += " · " + origem.FormaPagamentoDescricao;
        ItensTexto = string.Join(", ", origem.Itens.Select(item => $"{item.Quantity:0.###} {item.ProductName}"));
    }

    public OrcamentoRemoto Origem { get; }
    public string Rotulo { get; }
    public string ItensTexto { get; }
}

