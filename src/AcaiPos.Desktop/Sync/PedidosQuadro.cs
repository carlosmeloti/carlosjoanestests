using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.Sync;

public sealed class PedidosQuadro
{
    private readonly PedidoLocalService _local;
    private readonly ConfiguracaoService _config;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public PedidosQuadro(PedidoLocalService local, ConfiguracaoService config)
    {
        _local = local;
        _config = config;
    }

    public async Task<IReadOnlyList<PedidoRemoto>> ListarAsync(DateTime de, DateTime ate, CancellationToken cancellationToken = default)
    {
        var endereco = await EnderecoAsync();
        if (endereco is null)
            return await _local.ListarAsync(de, ate, cancellationToken);

        var lista = await _http.GetFromJsonAsync<List<PedidoRemoto>>(
            $"{endereco}/api/pedidos?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}",
            JsonLote.Opcoes,
            cancellationToken);
        return lista ?? [];
    }

    public Task<PedidoRemoto> CriarAsync(PedidoRemoto pedido, CancellationToken cancellationToken = default)
        => EnviarAsync(pedido, HttpMethod.Post, "/api/pedidos", () => _local.CriarAsync(pedido, cancellationToken), cancellationToken);

    public Task<PedidoRemoto> AvancarAsync(PedidoRemoto pedido, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new AtualizacaoPedido { UpdatedAt = pedido.UpdatedAt },
            HttpMethod.Post,
            $"/api/pedidos/{pedido.Id}/avancar",
            () => _local.AvancarAsync(pedido.Id, pedido.UpdatedAt, cancellationToken),
            cancellationToken);

    public Task<PedidoRemoto> IrParaAsync(PedidoRemoto pedido, StatusPedido status, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new DestinoPedido { UpdatedAt = pedido.UpdatedAt, Status = status },
            HttpMethod.Post,
            $"/api/pedidos/{pedido.Id}/ir",
            () => _local.IrParaAsync(pedido.Id, pedido.UpdatedAt, status, cancellationToken),
            cancellationToken);

    public Task<PedidoRemoto> CancelarAsync(PedidoRemoto pedido, string motivo, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new CancelamentoPedido { UpdatedAt = pedido.UpdatedAt, Motivo = motivo },
            HttpMethod.Post,
            $"/api/pedidos/{pedido.Id}/cancelar",
            () => _local.CancelarAsync(pedido.Id, pedido.UpdatedAt, motivo, cancellationToken),
            cancellationToken);

    public Task<PedidoRemoto> InformarFormaAsync(PedidoRemoto pedido, Guid? formaId, string? descricao, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new FormaPedido { UpdatedAt = pedido.UpdatedAt, FormaPagamentoId = formaId, FormaPagamentoDescricao = descricao },
            HttpMethod.Post,
            $"/api/pedidos/{pedido.Id}/forma",
            () => _local.InformarFormaAsync(pedido.Id, pedido.UpdatedAt, formaId, descricao, cancellationToken),
            cancellationToken);

    public Task<PedidoRemoto> EfetivarAsync(PedidoRemoto pedido, PagamentoPedido pagamento, CancellationToken cancellationToken = default)
    {
        pagamento.UpdatedAt = pedido.UpdatedAt;
        return EnviarAsync(
            pagamento,
            HttpMethod.Post,
            $"/api/pedidos/{pedido.Id}/pago",
            () => _local.EfetivarAsync(pedido.Id, pagamento, cancellationToken),
            cancellationToken);
    }

    private async Task<PedidoRemoto> EnviarAsync<T>(
        T corpo,
        HttpMethod metodo,
        string caminho,
        Func<Task<PedidoRemoto>> local,
        CancellationToken cancellationToken)
    {
        var endereco = await EnderecoAsync();
        if (endereco is null)
            return await local();

        using var requisicao = new HttpRequestMessage(metodo, $"{endereco}{caminho}")
        {
            Content = JsonContent.Create(corpo, options: JsonLote.Opcoes)
        };
        using var resposta = await _http.SendAsync(requisicao, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
        {
            var mensagem = await LerAsync(resposta, cancellationToken);
            throw new DomainException(string.IsNullOrWhiteSpace(mensagem) ? "Pedido não gravado." : mensagem);
        }

        var pedido = await resposta.Content.ReadFromJsonAsync<PedidoRemoto>(JsonLote.Opcoes, cancellationToken);
        return pedido ?? throw new DomainException("Pedido não gravado.");
    }

    private async Task<string?> EnderecoAsync()
    {
        var endereco = await _config.ObterEnderecoHubAsync();
        if (string.IsNullOrWhiteSpace(endereco))
            return null;
        if (!Uri.TryCreate(endereco.Trim(), UriKind.Absolute, out var uri))
            throw new DomainException("Endereço do hub é inválido.");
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
