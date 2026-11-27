using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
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
        var pendentes = await _local.ListarPendentesAsync(de, ate, cancellationToken);
        var endereco = await EnderecoAsync();
        if (endereco is null)
            return await _local.ListarAsync(de, ate, cancellationToken);

        try
        {
            var lista = await _http.GetFromJsonAsync<List<PedidoRemoto>>(
                $"{endereco}/api/pedidos?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}",
                JsonLote.Opcoes,
                cancellationToken);
            return Juntar(lista ?? [], pendentes);
        }
        catch (Exception ex) when (FalhaDeRede(ex, cancellationToken))
        {
            return pendentes;
        }
    }

    public async Task<PedidoRemoto> CriarAsync(PedidoRemoto pedido, CancellationToken cancellationToken = default)
    {
        if (pedido.Id == Guid.Empty)
            pedido.Id = Guid.NewGuid();
        if (string.IsNullOrWhiteSpace(pedido.Numero))
            pedido.Numero = Pedido.NumeroDe(pedido.Id);

        var endereco = await EnderecoAsync();
        if (endereco is null)
            return await _local.CriarAsync(pedido, cancellationToken);

        try
        {
            return await PostarAsync(endereco, "/api/pedidos", pedido, cancellationToken);
        }
        catch (Exception ex) when (FalhaDeRede(ex, cancellationToken))
        {
            return await _local.ReterAsync(pedido, cancellationToken);
        }
    }

    public async Task PublicarPendentesAsync(CancellationToken cancellationToken = default)
    {
        string? endereco;
        try
        {
            endereco = await EnderecoAsync();
        }
        catch (DomainException)
        {
            return;
        }

        if (endereco is null)
            return;

        var pendentes = await _local.ListarPendentesAsync(null, null, cancellationToken);
        foreach (var pedido in pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await PostarAsync(endereco, "/api/pedidos", pedido, cancellationToken);
                await _local.ConfirmarNoHubAsync(pedido.Id, pedido.UpdatedAt, cancellationToken);
            }
            catch (Exception ex) when (FalhaDeRede(ex, cancellationToken))
            {
            }
            catch (DomainException ex)
            {
                await _local.RegistrarRecusaHubAsync(pedido.Id, ex.Message, cancellationToken);
            }
        }
    }

    public Task<PedidoRemoto> AvancarAsync(PedidoRemoto pedido, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new AtualizacaoPedido { UpdatedAt = pedido.UpdatedAt },
            $"/api/pedidos/{pedido.Id}/avancar",
            () => _local.AvancarAsync(pedido.Id, pedido.UpdatedAt, cancellationToken),
            pedido.Id,
            cancellationToken);

    public Task<PedidoRemoto> IrParaAsync(PedidoRemoto pedido, StatusPedido status, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new DestinoPedido { UpdatedAt = pedido.UpdatedAt, Status = status },
            $"/api/pedidos/{pedido.Id}/ir",
            () => _local.IrParaAsync(pedido.Id, pedido.UpdatedAt, status, cancellationToken),
            pedido.Id,
            cancellationToken);

    public Task<PedidoRemoto> CancelarAsync(PedidoRemoto pedido, string motivo, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new CancelamentoPedido { UpdatedAt = pedido.UpdatedAt, Motivo = motivo },
            $"/api/pedidos/{pedido.Id}/cancelar",
            () => _local.CancelarAsync(pedido.Id, pedido.UpdatedAt, motivo, cancellationToken),
            pedido.Id,
            cancellationToken);

    public Task<PedidoRemoto> InformarFormaAsync(PedidoRemoto pedido, Guid? formaId, string? descricao, CancellationToken cancellationToken = default)
        => EnviarAsync(
            new FormaPedido { UpdatedAt = pedido.UpdatedAt, FormaPagamentoId = formaId, FormaPagamentoDescricao = descricao },
            $"/api/pedidos/{pedido.Id}/forma",
            () => _local.InformarFormaAsync(pedido.Id, pedido.UpdatedAt, formaId, descricao, cancellationToken),
            pedido.Id,
            cancellationToken);

    public async Task<StatusPedido?> LerAjusteAsync(CancellationToken cancellationToken = default)
    {
        var local = await _config.ObterAlteracaoPedidoAsync();
        string? endereco;
        try
        {
            endereco = await EnderecoAsync();
        }
        catch (DomainException)
        {
            return local;
        }

        if (endereco is null)
            return local;

        try
        {
            var ajuste = await _http.GetFromJsonAsync<AjusteAlteracaoPedido>(
                $"{endereco}/api/pedidos/ajuste",
                JsonLote.Opcoes,
                cancellationToken);
            var remoto = Pedido.CorteAlteracao(ajuste?.AlteracaoApartirDe);
            if (remoto != local)
                await _config.DefinirAlteracaoPedidoAsync(remoto, cancellationToken);
            return remoto;
        }
        catch (Exception ex) when (FalhaDeRede(ex, cancellationToken))
        {
            return local;
        }
    }

    public async Task PublicarAjusteAsync(StatusPedido? limite, CancellationToken cancellationToken = default)
    {
        var endereco = await EnderecoAsync();
        if (endereco is null)
            return;

        using var resposta = await _http.PutAsJsonAsync(
            $"{endereco}/api/pedidos/ajuste",
            new AjusteAlteracaoPedido { AlteracaoApartirDe = Pedido.CorteAlteracao(limite) },
            JsonLote.Opcoes,
            cancellationToken);
        if ((int)resposta.StatusCode >= 500)
            throw new HttpRequestException($"Hub respondeu {(int)resposta.StatusCode}.");
        if (!resposta.IsSuccessStatusCode)
        {
            var mensagem = await LerAsync(resposta, cancellationToken);
            throw new DomainException(string.IsNullOrWhiteSpace(mensagem) ? "Limite não gravado." : mensagem);
        }
    }

    public async Task<PedidoRemoto> SubstituirItensAsync(PedidoRemoto pedido, ItensPedido corpo, CancellationToken cancellationToken = default)
    {
        var limite = await _config.ObterAlteracaoPedidoAsync();
        return await EnviarAsync(
            corpo,
            $"/api/pedidos/{pedido.Id}/itens",
            () => _local.SubstituirItensAsync(pedido.Id, corpo, limite, cancellationToken),
            pedido.Id,
            cancellationToken);
    }

    public Task<PedidoRemoto> EfetivarAsync(PedidoRemoto pedido, PagamentoPedido pagamento, CancellationToken cancellationToken = default)
    {
        pagamento.UpdatedAt = pedido.UpdatedAt;
        return EnviarAsync(
            pagamento,
            $"/api/pedidos/{pedido.Id}/pago",
            () => _local.EfetivarAsync(pedido.Id, pagamento, cancellationToken),
            pedido.Id,
            cancellationToken);
    }

    private async Task<PedidoRemoto> EnviarAsync<T>(
        T corpo,
        string caminho,
        Func<Task<PedidoRemoto>> local,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (await _local.PendenteAsync(id, cancellationToken))
            return await local();

        var endereco = await EnderecoAsync();
        if (endereco is null)
            return await local();

        return await PostarAsync(endereco, caminho, corpo, cancellationToken);
    }

    private async Task<PedidoRemoto> PostarAsync<T>(
        string endereco,
        string caminho,
        T corpo,
        CancellationToken cancellationToken)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, $"{endereco}{caminho}")
        {
            Content = JsonContent.Create(corpo, options: JsonLote.Opcoes)
        };
        using var resposta = await _http.SendAsync(requisicao, cancellationToken);
        if ((int)resposta.StatusCode >= 500)
            throw new HttpRequestException($"Hub respondeu {(int)resposta.StatusCode}.");
        if (!resposta.IsSuccessStatusCode)
        {
            var mensagem = await LerAsync(resposta, cancellationToken);
            throw new DomainException(string.IsNullOrWhiteSpace(mensagem) ? "Pedido não gravado." : mensagem);
        }

        var pedido = await resposta.Content.ReadFromJsonAsync<PedidoRemoto>(JsonLote.Opcoes, cancellationToken);
        return pedido ?? throw new DomainException("Pedido não gravado.");
    }

    private static IReadOnlyList<PedidoRemoto> Juntar(
        IReadOnlyList<PedidoRemoto> hub,
        IReadOnlyList<PedidoRemoto> pendentes)
    {
        var porId = hub.ToDictionary(item => item.Id);
        foreach (var pendente in pendentes)
            porId[pendente.Id] = pendente;
        return porId.Values.OrderByDescending(item => item.CriadoEm).ToList();
    }

    private static bool FalhaDeRede(Exception ex, CancellationToken cancellationToken)
        => !cancellationToken.IsCancellationRequested
            && ex is HttpRequestException or IOException or TaskCanceledException or JsonException;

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
