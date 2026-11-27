using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Pessoa)]
[Route("api/entradas-nfe")]
[Tags("Entrada de NFe")]
public sealed class EntradasNFeController : ControllerBase
{
    private readonly EntradaNFeService _servico;

    public EntradasNFeController(EntradaNFeService servico) => _servico = servico;

    [HttpPost("previa")]
    [EndpointSummary("Lê o XML da NFe modelo 55 e devolve a nota casada com o cadastro da empresa.")]
    public Task<IActionResult> Previa(PreviaEntradaPedido pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.PreviaAsync(Loja(), pedido.Xml, cancellationToken)));

    [HttpGet("produtos")]
    [EndpointSummary("Busca produto da empresa para vincular um item da nota.")]
    public Task<IActionResult> Produtos([FromQuery] string? termo, [FromQuery] string? cnpj, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.BuscarProdutosAsync(Loja(), termo, cnpj, cancellationToken)));

    [HttpPost]
    [EndpointSummary("Recebe a nota: cria o que falta, soma o saldo da loja e guarda a chave.")]
    public Task<IActionResult> Confirmar(ConfirmarEntradaPedido pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.ConfirmarAsync(Loja(), Operador(), pedido, cancellationToken)));

    [HttpPost("{id:guid}/cancelamento")]
    [EndpointSummary("Desfaz o recebimento gravado por este importador e libera a chave.")]
    public Task<IActionResult> Cancelar(Guid id, CancellationToken cancellationToken)
        => Executar(async () =>
        {
            await _servico.CancelarAsync(Loja(), id, cancellationToken);
            return Ok(new { mensagem = "Recebimento cancelado." });
        });

    private IActionResult? Exigir()
        => User.HasClaim("permissao", Permissao.CatalogoGerir)
            ? null
            : StatusCode(StatusCodes.Status403Forbidden, new { mensagem = "Sem permissão para lançar nota de entrada." });

    private Guid Loja() => Guid.Parse(User.FindFirst("store_id")!.Value);

    private Guid? Operador()
        => Guid.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
        var negado = Exigir();
        if (negado is not null)
            return negado;
        try
        {
            return await acao();
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException)
        {
            var recusa = ex as RecusaApiException;
            return StatusCode(recusa?.StatusCode ?? StatusCodes.Status400BadRequest, new { mensagem = ex.Message });
        }
    }
}
