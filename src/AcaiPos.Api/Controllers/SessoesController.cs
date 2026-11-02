using AcaiPos.Api.Dtos;
using AcaiPos.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Route("api/sessoes")]
[Tags("Sessão")]
[EnableRateLimiting("tokens")]
public sealed class SessoesController : ControllerBase
{
    private readonly SessaoService _service;

    public SessoesController(SessaoService service) => _service = service;

    [HttpPost]
    [EndpointSummary("Entra com usuário e senha e devolve o token da pessoa.")]
    [ProducesResponseType<SessaoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Entrar(SessaoPedido pedido, CancellationToken cancellationToken)
    {
        var resultado = await _service.EntrarAsync(pedido, cancellationToken);
        return resultado.Resposta is null
            ? StatusCode(resultado.Status, new { mensagem = resultado.Mensagem })
            : Ok(resultado.Resposta);
    }
}
