using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using AcaiPos.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Tags("Pessoas")]
public sealed class PessoasController : ControllerBase
{
    private readonly PessoasService _service;
    private readonly IConfiguration _configuration;

    public PessoasController(PessoasService service, IConfiguration configuration)
    {
        _service = service;
        _configuration = configuration;
    }

    [HttpPost("api/clientes")]
    public Task<IActionResult> GravarCliente(
        PessoaPedido pedido,
        [FromHeader(Name = "X-Chave-Admin")] string? chaveAdmin,
        CancellationToken cancellationToken)
        => GravarAsync(chaveAdmin, pedido, () => _service.UpsertClienteAsync(ResolverLoja(chaveAdmin, pedido.LojaId), pedido, cancellationToken));

    [Authorize(Policy = Politicas.Terminal)]
    [HttpGet("api/clientes")]
    public async Task<IActionResult> ObterClientes([FromQuery] DateTime? desde, CancellationToken cancellationToken)
        => Ok(await _service.ObterClientesAsync(LojaDoToken(), desde, cancellationToken));

    [HttpPost("api/vendedores")]
    public Task<IActionResult> GravarVendedor(
        PessoaPedido pedido,
        [FromHeader(Name = "X-Chave-Admin")] string? chaveAdmin,
        CancellationToken cancellationToken)
        => GravarAsync(chaveAdmin, pedido, () => _service.UpsertVendedorAsync(ResolverLoja(chaveAdmin, pedido.LojaId), pedido, cancellationToken));

    [Authorize(Policy = Politicas.Terminal)]
    [HttpGet("api/vendedores")]
    public async Task<IActionResult> ObterVendedores([FromQuery] DateTime? desde, CancellationToken cancellationToken)
        => Ok(await _service.ObterVendedoresAsync(LojaDoToken(), desde, cancellationToken));

    private async Task<IActionResult> GravarAsync(string? chaveAdmin, PessoaPedido pedido, Func<Task<PessoaPedido>> gravar)
    {
        try
        {
            ResolverLoja(chaveAdmin, pedido.LojaId);
            return Ok(await gravar());
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException or UnauthorizedAccessException)
        {
            var recusa = ex as RecusaApiException;
            var status = ex is UnauthorizedAccessException
                ? StatusCodes.Status401Unauthorized
                : recusa?.StatusCode ?? StatusCodes.Status400BadRequest;
            return StatusCode(status, new { mensagem = ex.Message });
        }
    }

    private Guid ResolverLoja(string? chaveAdmin, Guid lojaCorpo)
    {
        var esperada = _configuration["Sync:ChaveAdmin"] ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(chaveAdmin) && SegredoHasher.Iguais(chaveAdmin, esperada))
        {
            if (lojaCorpo == Guid.Empty)
                throw new RecusaApiException("Loja é obrigatória.");
            return lojaCorpo;
        }

        if (User.HasClaim(Politicas.ClaimUso, Politicas.UsoTerminal))
            return LojaDoToken();

        throw new UnauthorizedAccessException("Não autorizado.");
    }

    private Guid LojaDoToken() => Guid.Parse(User.FindFirst("store_id")!.Value);
}
