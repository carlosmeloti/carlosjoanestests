using AcaiPos.Api.Seguranca;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Route("api/saude")]
[Tags("Saúde")]
public sealed class SaudeController : ControllerBase
{
    private readonly IConfiguration _configuration;

    public SaudeController(IConfiguration configuration) => _configuration = configuration;

    [HttpGet]
    [EndpointSummary("Informa se a API está online. Exige a chave de administração.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Consultar([FromHeader(Name = "X-Chave-Admin")] string? chaveAdmin)
    {
        var esperada = _configuration["Sync:ChaveAdmin"] ?? string.Empty;
        if (string.IsNullOrEmpty(chaveAdmin) || !SegredoHasher.Iguais(chaveAdmin, esperada))
            return Unauthorized();

        return Ok(new { online = true });
    }
}
