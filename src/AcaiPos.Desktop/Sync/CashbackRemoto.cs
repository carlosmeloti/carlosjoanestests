using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Application.Services;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.Sync;

public sealed class CashbackRemoto
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly InscricaoTerminalService _inscricao;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private string? _token;
    private DateTime _expiraUtc;

    public CashbackRemoto(InscricaoTerminalService inscricao)
    {
        _inscricao = inscricao;
    }

    public async Task<bool> ProgramaAtivoAsync(CancellationToken cancellationToken = default)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        prazo.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            var programa = await EnviarAsync<ProgramaRemoto>(HttpMethod.Get, "/api/cashback/programa", null, prazo.Token);
            return programa?.Ativo == true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task<CarteiraRemota?> ConsultarAsync(Guid clienteId, CancellationToken cancellationToken = default)
        => await EnviarAsync<CarteiraRemota>(HttpMethod.Get, $"/api/cashback/carteiras/{clienteId}", null, cancellationToken);

    public async Task<SimulacaoRemota?> SimularAsync(Guid clienteId, decimal subtotal, decimal desconto, decimal acrescimo, decimal cashback, CancellationToken cancellationToken = default)
        => await EnviarAsync<SimulacaoRemota>(HttpMethod.Post, "/api/cashback/simulacoes", new
        {
            clienteId,
            subtotal,
            desconto,
            acrescimo,
            cashback
        }, cancellationToken);

    public async Task<ReservaRemota?> ReservarAsync(string chave, Guid clienteId, decimal valor, decimal subtotal, decimal desconto, decimal acrescimo, CancellationToken cancellationToken = default)
        => await EnviarAsync<ReservaRemota>(HttpMethod.Post, "/api/cashback/resgates", new
        {
            chave,
            clienteId,
            valor,
            subtotal,
            desconto,
            acrescimo
        }, cancellationToken);

    public async Task ConfirmarAsync(Guid reservaId, Guid vendaId, CancellationToken cancellationToken = default)
        => await EnviarAsync<ReservaRemota>(HttpMethod.Post, $"/api/cashback/resgates/{reservaId}/confirmar", new { vendaId }, cancellationToken);

    public async Task CancelarAsync(Guid reservaId, CancellationToken cancellationToken = default)
        => await EnviarAsync<ReservaRemota>(HttpMethod.Post, $"/api/cashback/resgates/{reservaId}/cancelar", new { }, cancellationToken);

    private async Task<T?> EnviarAsync<T>(HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
    {
        var inscricao = await _inscricao.ObterAsync();
        var segredo = _inscricao.RevelarSegredo();
        if (inscricao is null || !inscricao.TemSegredo || string.IsNullOrWhiteSpace(segredo))
            return default;

        var token = await TokenAsync(inscricao.EnderecoApi, inscricao.TerminalId, segredo, cancellationToken);
        if (token is null)
            return default;

        using var pedido = new HttpRequestMessage(metodo, inscricao.EnderecoApi + caminho);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null)
            pedido.Content = JsonContent.Create(corpo, options: Json);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
        {
            var erro = await resposta.Content.ReadFromJsonAsync<ErroRemoto>(Json, cancellationToken);
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(erro?.Mensagem) ? "Cashback recusado." : erro.Mensagem);
        }

        if (resposta.Content.Headers.ContentLength == 0)
            return default;
        return await resposta.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
    }

    private async Task<string?> TokenAsync(string endereco, Guid terminalId, string segredo, CancellationToken cancellationToken)
    {
        if (_token is not null && DateTime.UtcNow < _expiraUtc)
            return _token;

        using var pedido = new HttpRequestMessage(HttpMethod.Post, endereco + "/api/tokens")
        {
            Content = JsonContent.Create(new { terminalId, segredo })
        };
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            return null;
        var corpo = await resposta.Content.ReadFromJsonAsync<TokenRemoto>(Json, cancellationToken);
        _token = corpo?.AccessToken;
        _expiraUtc = DateTime.UtcNow.AddMinutes(10);
        return _token;
    }

    private sealed record ProgramaRemoto(bool Ativo);
    private sealed record ErroRemoto(string? Mensagem);
    private sealed record TokenRemoto(string? AccessToken);
}

public sealed record CarteiraRemota(decimal Pendente, decimal Disponivel, decimal Reservado, decimal Devedor, DateTime ConsultadoEmUtc);
public sealed record SimulacaoRemota(decimal Previsto, decimal MaximoResgatavel, TratamentoFiscalCashback? TratamentoFiscal);
public sealed record ReservaRemota(Guid Id, decimal Valor, TratamentoFiscalCashback TratamentoFiscal, DateTime ExpiraEm);
