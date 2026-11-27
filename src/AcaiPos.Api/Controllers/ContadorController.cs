using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Route("api/contador")]
[Tags("Contador")]
public sealed class ContadorController : ControllerBase
{
    private readonly ContadorService _service;
    private readonly IConfiguration _configuration;

    public ContadorController(ContadorService service, IConfiguration configuration)
    {
        _service = service;
        _configuration = configuration;
    }

    [HttpPut("lojas/{lojaId:guid}/cnpj")]
    [EndpointSummary("Vincula o CNPJ da loja. O PDV não envia esse dado.")]
    public async Task<IActionResult> DefinirCnpj(
        Guid lojaId,
        CnpjLojaPedido pedido,
        [FromHeader(Name = "X-Chave-Admin")] string? chave,
        CancellationToken cancellationToken)
    {
        if (!ChaveConfere(chave))
            return Unauthorized();

        try
        {
            await _service.DefinirCnpjAsync(lojaId, pedido.Cnpj, cancellationToken);
            return Ok();
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    [HttpPost("desafios")]
    [EnableRateLimiting("tokens")]
    [EndpointSummary("Entrega um nonce para o certificado A1 assinar.")]
    [ProducesResponseType<DesafioContadorResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Desafiar(DesafioContadorPedido pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _service.DesafiarAsync(pedido.Cnpj, cancellationToken));
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    [HttpPost("sessoes")]
    [EnableRateLimiting("tokens")]
    [EndpointSummary("Entra com a posse do A1. O arquivo e a senha não trafegam.")]
    [ProducesResponseType<SessaoContadorResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Entrar(SessaoContadorPedido pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _service.EntrarAsync(pedido, cancellationToken));
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    [HttpGet("vendas")]
    [Authorize(Policy = Politicas.Contador)]
    [EndpointSummary("Lista as vendas com NFC-e do período. O fim é exclusivo.")]
    [ProducesResponseType<IReadOnlyList<VendaFiscalResumo>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] DateTime desde, [FromQuery] DateTime ate, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _service.ListarAsync(LojaId(), desde, ate, cancellationToken));
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    [HttpGet("vendas/{vendaId:guid}")]
    [Authorize(Policy = Politicas.Contador)]
    [ProducesResponseType<VendaFiscalDetalhe>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Detalhar(Guid vendaId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _service.DetalharAsync(LojaId(), vendaId, cancellationToken));
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    [HttpGet("vendas/{vendaId:guid}/xml")]
    [Authorize(Policy = Politicas.Contador)]
    public async Task<IActionResult> Xml(Guid vendaId, CancellationToken cancellationToken)
        => await ArquivoAsync(vendaId, evento: false, cancellationToken);

    [HttpGet("vendas/{vendaId:guid}/evento")]
    [Authorize(Policy = Politicas.Contador)]
    public async Task<IActionResult> Evento(Guid vendaId, CancellationToken cancellationToken)
        => await ArquivoAsync(vendaId, evento: true, cancellationToken);

    [HttpGet("xml.zip")]
    [Authorize(Policy = Politicas.Contador)]
    public async Task<IActionResult> Zip([FromQuery] DateTime desde, [FromQuery] DateTime ate, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await _service.ZipAsync(LojaId(), desde, ate, cancellationToken);
            return File(bytes, "application/zip", "nfce.zip");
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    private async Task<IActionResult> ArquivoAsync(Guid vendaId, bool evento, CancellationToken cancellationToken)
    {
        try
        {
            var (conteudo, nome) = await _service.XmlAsync(LojaId(), vendaId, evento, cancellationToken);
            return File(conteudo, "application/xml", nome);
        }
        catch (RecusaApiException ex)
        {
            return StatusCode(ex.StatusCode, new { mensagem = ex.Message });
        }
    }

    private bool ChaveConfere(string? chave)
    {
        var esperada = _configuration["Sync:ChaveAdmin"] ?? string.Empty;
        return !string.IsNullOrEmpty(chave) && SegredoHasher.Iguais(chave, esperada);
    }

    private Guid LojaId() => Guid.Parse(User.FindFirst("store_id")!.Value);
}
