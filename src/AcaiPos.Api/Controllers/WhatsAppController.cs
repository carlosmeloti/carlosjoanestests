using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using AcaiPos.Api.WhatsApp;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Route("cardapio")]
[EnableRateLimiting("publico")]
public sealed class CardapioController : ControllerBase
{
    private readonly WhatsAppServico _servico;

    public CardapioController(WhatsAppServico servico)
    {
        _servico = servico;
    }

    [HttpGet("{lojaId:guid}")]
    public ContentResult Pagina(Guid lojaId)
        => Content(CardapioPagina.Html(lojaId), "text/html; charset=utf-8");

    [HttpGet("{lojaId:guid}/dados")]
    public async Task<IActionResult> Dados(Guid lojaId, [FromQuery] string? wa, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _servico.DadosAsync(lojaId, wa, cancellationToken));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpPost("{lojaId:guid}/pedidos")]
    public async Task<IActionResult> Gravar(Guid lojaId, PedidoCardapio pedido, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _servico.RegistrarAsync(lojaId, pedido, cancellationToken));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpGet("pedido/{id:guid}")]
    public async Task<IActionResult> Consultar(Guid id, [FromQuery] string t, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _servico.ConsultarAsync(id, t, cancellationToken));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpGet("pedido/{id:guid}/qr")]
    public async Task<IActionResult> Qr(Guid id, [FromQuery] string t, CancellationToken cancellationToken)
    {
        try
        {
            var png = await _servico.QrAsync(id, t, cancellationToken);
            return png is null ? NotFound() : File(png, "image/png");
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpPost("pedido/{id:guid}/cobranca")]
    public async Task<IActionResult> Cobranca(Guid id, [FromQuery] string t, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _servico.NovaCobrancaAsync(id, t, cancellationToken));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }
}

[ApiController]
[Route("api/whatsapp")]
public sealed class WhatsAppController : ControllerBase
{
    private readonly WhatsAppServico _servico;
    private readonly IConfiguration _configuration;

    public WhatsAppController(WhatsAppServico servico, IConfiguration configuration)
    {
        _servico = servico;
        _configuration = configuration;
    }

    [Authorize(Policy = Politicas.Terminal)]
    [HttpGet("pedidos")]
    public async Task<LoteWhatsApp> Pedidos(CancellationToken cancellationToken)
        => await _servico.ListarParaHubAsync(Loja(), cancellationToken);

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("pedidos/{id:guid}/acusar")]
    public async Task<IActionResult> Acusar(Guid id, AcusoWhatsApp corpo, CancellationToken cancellationToken)
    {
        try
        {
            await _servico.AcusarAsync(Loja(), id, corpo.VersaoCobranca, cancellationToken);
            return Ok();
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("pedidos/{id:guid}/status")]
    public async Task<IActionResult> Status(Guid id, StatusWhatsApp corpo, CancellationToken cancellationToken)
    {
        try
        {
            await _servico.AplicarStatusAsync(Loja(), id, corpo.Status, cancellationToken);
            return Ok();
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpPost("numeros")]
    public async Task<IActionResult> Numero(NumeroWhatsAppPedido pedido, [FromHeader(Name = "X-Chave-Admin")] string? chave, CancellationToken cancellationToken)
    {
        var esperada = _configuration["Sync:ChaveAdmin"] ?? string.Empty;
        if (string.IsNullOrEmpty(chave) || !SegredoHasher.Iguais(chave, esperada))
            return Unauthorized();
        try
        {
            await _servico.VincularNumeroAsync(pedido.PhoneNumberId, pedido.LojaId, pedido.DisplayNumber, cancellationToken);
            return Ok();
        }
        catch (DomainException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    private Guid Loja() => Guid.Parse(User.FindFirst("store_id")!.Value);
}

public sealed class NumeroWhatsAppPedido
{
    public string PhoneNumberId { get; set; } = string.Empty;
    public Guid LojaId { get; set; }
    public string? DisplayNumber { get; set; }
}

[ApiController]
[Route("webhook/whatsapp")]
public sealed class WhatsAppWebhookController : ControllerBase
{
    private readonly WhatsAppServico _servico;
    private readonly IConfiguration _configuration;

    public WhatsAppWebhookController(WhatsAppServico servico, IConfiguration configuration)
    {
        _servico = servico;
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult Verificar(
        [FromQuery(Name = "hub.mode")] string? modo,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? desafio)
    {
        var esperado = _configuration["WhatsApp:VerifyToken"] ?? string.Empty;
        if (!_servico.WebhookConfere(modo, token, esperado) || string.IsNullOrEmpty(desafio))
            return Unauthorized();
        return Content(desafio, "text/plain");
    }

    [HttpPost]
    public async Task<IActionResult> Receber(CancellationToken cancellationToken)
    {
        using var leitor = new StreamReader(Request.Body);
        var corpo = await leitor.ReadToEndAsync(cancellationToken);
        var segredo = _configuration["WhatsApp:AppSecret"] ?? string.Empty;
        if (!WhatsAppAssinatura.Confere(segredo, corpo, Request.Headers["X-Hub-Signature-256"].ToString()))
            return Unauthorized();
        var baseUrl = _configuration["WhatsApp:EnderecoPublico"];
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = $"{Request.Scheme}://{Request.Host}";
        await _servico.ReceberMensagemAsync(corpo, baseUrl, cancellationToken);
        return Ok();
    }
}

[ApiController]
[Route("api/pix")]
public sealed class PixController : ControllerBase
{
    private readonly WhatsAppServico _servico;

    public PixController(WhatsAppServico servico)
    {
        _servico = servico;
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> Receber(CancellationToken cancellationToken)
    {
        using var leitor = new StreamReader(Request.Body);
        var corpo = await leitor.ReadToEndAsync(cancellationToken);
        try
        {
            await _servico.ReceberPixAsync(Request.Headers["X-Pix-Segredo"].ToString(), corpo, cancellationToken);
            return Ok();
        }
        catch (DomainException ex)
        {
            return Unauthorized(new { mensagem = ex.Message });
        }
    }
}
