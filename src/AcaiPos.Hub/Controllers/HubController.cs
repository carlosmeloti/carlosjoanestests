using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Hub.Services;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Hub.Controllers;

[ApiController]
[Route("api")]
public sealed class HubController : ControllerBase
{
    private readonly OrcamentoService _orcamentos;
    private readonly PedidoService _pedidos;

    public HubController(OrcamentoService orcamentos, PedidoService pedidos)
    {
        _orcamentos = orcamentos;
        _pedidos = pedidos;
    }

    [HttpGet("catalogo")]
    public async Task<CatalogoHub> Catalogo(CancellationToken cancellationToken)
        => await _orcamentos.CatalogoAsync(cancellationToken);

    [HttpGet("clientes")]
    public async Task<PessoasRecebidas> Clientes(CancellationToken cancellationToken)
        => await _orcamentos.PessoasAsync("cliente", cancellationToken);

    [HttpPost("clientes")]
    public async Task<IActionResult> GravarCliente(PessoaRemota pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.GravarClienteAsync(pedido, cancellationToken));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpGet("vendedores")]
    public async Task<PessoasRecebidas> Vendedores(CancellationToken cancellationToken)
        => await _orcamentos.PessoasAsync("vendedor", cancellationToken);

    [HttpPost("sessao")]
    public async Task<IActionResult> Sessao(SessaoPedido pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.EntrarAsync(pedido.Username, pedido.Pin, cancellationToken));
        }
        catch (DomainException ex)
        {
            return Unauthorized(new { mensagem = ex.Message });
        }
    }

    [HttpGet("orcamentos")]
    public async Task<List<OrcamentoRemoto>> Orcamentos(
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        CancellationToken cancellationToken)
        => await _orcamentos.AbertosAsync(de, ate, cancellationToken);

    [HttpPost("orcamentos")]
    public async Task<IActionResult> Gravar(OrcamentoRemoto pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.GravarAsync(pedido, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPut("orcamentos/{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, OrcamentoRemoto pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.AtualizarAsync(id, pedido, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("orcamentos/{id:guid}/assumir")]
    public async Task<IActionResult> Assumir(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.AssumirAsync(id, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("orcamentos/{id:guid}/liberar")]
    public async Task<IActionResult> Liberar(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.LiberarAsync(id, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("orcamentos/{id:guid}/efetivar")]
    public async Task<IActionResult> Efetivar(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _orcamentos.EfetivarAsync(id, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpGet("pedidos/ajuste")]
    public async Task<AjusteAlteracaoPedido> AjustePedido(CancellationToken cancellationToken)
        => await _pedidos.ObterAjusteAsync(cancellationToken);

    [HttpPut("pedidos/ajuste")]
    public async Task<IActionResult> GravarAjustePedido(AjusteAlteracaoPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.DefinirAjusteAsync(corpo.AlteracaoApartirDe, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpGet("pedidos")]
    public async Task<List<PedidoRemoto>> Pedidos(
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        CancellationToken cancellationToken)
        => await _pedidos.ListarAsync(de, ate, cancellationToken);

    [HttpPost("pedidos")]
    public async Task<IActionResult> GravarPedido(PedidoRemoto pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.GravarAsync(pedido, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/avancar")]
    public async Task<IActionResult> AvancarPedido(Guid id, AtualizacaoPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.AvancarAsync(id, corpo.UpdatedAt, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/ir")]
    public async Task<IActionResult> IrPedido(Guid id, DestinoPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.IrParaAsync(id, corpo.UpdatedAt, corpo.Status, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/cancelar")]
    public async Task<IActionResult> CancelarPedido(Guid id, CancelamentoPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.CancelarAsync(id, corpo.UpdatedAt, corpo.Motivo, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/forma")]
    public async Task<IActionResult> InformarFormaPedido(Guid id, FormaPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.InformarFormaAsync(id, corpo, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/itens")]
    public async Task<IActionResult> SubstituirItens(Guid id, ItensPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.SubstituirItensAsync(id, corpo, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    [HttpPost("pedidos/{id:guid}/pago")]
    public async Task<IActionResult> PagoPedido(Guid id, PagamentoPedido corpo, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _pedidos.EfetivarAsync(id, corpo, cancellationToken));
        }
        catch (DomainException ex)
        {
            return StatusOrcamento(ex);
        }
    }

    private ObjectResult StatusOrcamento(DomainException ex)
    {
        var status = ex.Message.Contains("não encontrado", StringComparison.OrdinalIgnoreCase)
            ? StatusCodes.Status404NotFound
            : ex.Message.Contains("atualizado em outra tela", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("já", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("não está", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("ainda não", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;
        return StatusCode(status, new { mensagem = ex.Message });
    }
}
