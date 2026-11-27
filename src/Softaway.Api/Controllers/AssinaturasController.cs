using Microsoft.AspNetCore.Mvc;
using Softaway.Api.Dtos;
using Softaway.Api.Seguranca;
using Softaway.Api.Services;

namespace Softaway.Api.Controllers;

[ApiController]
[Route("api/assinaturas")]
[Tags("Assinaturas")]
public sealed class AssinaturasController : ControllerBase
{
    private readonly AssinaturaService _service;
    private readonly ChaveAdmin _chave;

    public AssinaturasController(AssinaturaService service, ChaveAdmin chave)
    {
        _service = service;
        _chave = chave;
    }

    [HttpGet("{cnpj}")]
    [EndpointSummary("Diz se a assinatura do CNPJ vale e qual é o endereço da API do cliente.")]
    [ProducesResponseType<AssinaturaResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(string cnpj, CancellationToken cancellationToken)
    {
        var resposta = await _service.ConsultarAsync(cnpj, cancellationToken);
        return resposta is null
            ? NotFound(new { mensagem = "Assinatura não encontrada." })
            : Ok(resposta);
    }

    [HttpPost]
    [EndpointSummary("Grava ou atualiza a assinatura. O certificado não entra neste contrato.")]
    [ProducesResponseType<AssinaturaResposta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Gravar(
        AssinaturaPedido pedido,
        [FromHeader(Name = "X-Chave-Admin")] string? chave,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(chave) || !string.Equals(chave, _chave.Valor, StringComparison.Ordinal))
            return Unauthorized();

        var (resposta, erro) = await _service.GravarAsync(pedido, cancellationToken);
        return resposta is null
            ? BadRequest(new { mensagem = erro })
            : Ok(resposta);
    }
}
