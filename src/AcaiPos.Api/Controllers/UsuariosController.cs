using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Tags("Usuários")]
public sealed class UsuariosController : ControllerBase
{
    private readonly UsuariosService _service;
    private readonly IConfiguration _configuration;

    public UsuariosController(UsuariosService service, IConfiguration configuration)
    {
        _service = service;
        _configuration = configuration;
    }

    [HttpPost("api/usuarios/inicial")]
    [EndpointSummary("Cria o primeiro administrador da loja. Só vale enquanto a loja não tem usuários.")]
    [ProducesResponseType<UsuarioGestaoItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Inicial(
        UsuarioInicialRequest pedido,
        [FromHeader(Name = "X-Chave-Admin")] string? chaveAdmin,
        CancellationToken cancellationToken)
    {
        if (!ChaveAdminConfere(chaveAdmin))
            return Unauthorized();

        try
        {
            return Ok(await _service.InicialAsync(pedido, cancellationToken));
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException)
        {
            var recusa = ex as RecusaApiException;
            return StatusCode(recusa?.StatusCode ?? StatusCodes.Status400BadRequest, new { mensagem = ex.Message });
        }
    }

    [Authorize(Policy = Politicas.TerminalOuPessoa)]
    [HttpGet("api/usuarios")]
    [EndpointSummary("Lista os usuários da loja. O terminal recebe o hash do PIN; a pessoa, uma página do cadastro sem segredo.")]
    public async Task<IActionResult> Obter(
        [FromQuery] DateTime? desde,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        [FromQuery] string? termo = null,
        [FromQuery] string? campo = null,
        CancellationToken cancellationToken = default)
    {
        var lojaId = LojaDoToken();
        if (User.HasClaim(Politicas.ClaimUso, Politicas.UsoTerminal))
            return Ok(await _service.DescerAsync(lojaId, desde, cancellationToken));

        var negado = SemPermissao();
        return negado ?? Ok(await _service.ListarAsync(lojaId, pagina, tamanho, termo, campo, cancellationToken));
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpPost("api/usuarios")]
    [EndpointSummary("Cria um usuário na loja do token.")]
    public async Task<IActionResult> Criar(UsuarioPedido pedido, CancellationToken cancellationToken)
    {
        var negado = SemPermissao();
        if (negado is not null)
            return negado;

        try
        {
            return Ok(await _service.CriarAsync(LojaDoToken(), pedido, cancellationToken));
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException)
        {
            var recusa = ex as RecusaApiException;
            return StatusCode(recusa?.StatusCode ?? StatusCodes.Status400BadRequest, new { mensagem = ex.Message });
        }
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpPut("api/usuarios/{id:guid}")]
    [EndpointSummary("Atualiza um usuário da loja do token.")]
    public async Task<IActionResult> Atualizar(Guid id, UsuarioPedido pedido, CancellationToken cancellationToken)
    {
        var negado = SemPermissao();
        if (negado is not null)
            return negado;

        try
        {
            return Ok(await _service.AtualizarAsync(LojaDoToken(), id, pedido, cancellationToken));
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException)
        {
            var recusa = ex as RecusaApiException;
            return StatusCode(recusa?.StatusCode ?? StatusCodes.Status400BadRequest, new { mensagem = ex.Message });
        }
    }

    private IActionResult? SemPermissao()
        => User.HasClaim("permissao", Permissao.UsuariosGerir)
            ? null
            : StatusCode(StatusCodes.Status403Forbidden, new { mensagem = "Sem permissão para gerenciar usuários." });

    private bool ChaveAdminConfere(string? chaveAdmin)
    {
        var esperada = _configuration["Sync:ChaveAdmin"] ?? string.Empty;
        return !string.IsNullOrEmpty(chaveAdmin) && SegredoHasher.Iguais(chaveAdmin, esperada);
    }

    private Guid LojaDoToken() => Guid.Parse(User.FindFirst("store_id")!.Value);
}
