using AcaiPos.Api.Dtos;
using AcaiPos.Api.Seguranca;
using AcaiPos.Api.Services;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcaiPos.Api.Controllers;

[ApiController]
[Tags("Cashback")]
public sealed class CashbackController : ControllerBase
{
    private readonly CashbackServico _servico;

    public CashbackController(CashbackServico servico)
    {
        _servico = servico;
    }

    [Authorize(Policy = Politicas.TerminalOuPessoa)]
    [HttpGet("api/cashback/programa")]
    public async Task<IActionResult> Programa(CancellationToken cancellationToken)
    {
        var negado = ExigirConsulta();
        return negado ?? await Executar(async () => Ok(await _servico.ObterProgramaAsync(Loja(), cancellationToken)));
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpPut("api/cashback/programa")]
    public async Task<IActionResult> SalvarPrograma(ProgramaCashbackPedido pedido, CancellationToken cancellationToken)
    {
        var negado = Exigir(Permissao.FidelidadeGerir, "Sem permissão para gerir a fidelização.");
        return negado ?? await Executar(async () => Ok(await _servico.SalvarProgramaAsync(Loja(), pedido, cancellationToken)));
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpGet("api/cashback/clientes")]
    public async Task<IActionResult> Clientes(
        [FromQuery] string? termo,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        CancellationToken cancellationToken = default)
    {
        var negado = ExigirConsulta();
        return negado ?? await Executar(async () => Ok(await _servico.BuscarClientesAsync(Loja(), termo, pagina, tamanho, cancellationToken)));
    }

    [Authorize(Policy = Politicas.TerminalOuPessoa)]
    [HttpGet("api/cashback/carteiras/{clienteId:guid}")]
    public async Task<IActionResult> Carteira(Guid clienteId, CancellationToken cancellationToken)
    {
        var negado = ExigirConsulta();
        return negado ?? await Executar(async () => Ok(await _servico.ConsultarAsync(Loja(), clienteId, cancellationToken)));
    }

    [Authorize(Policy = Politicas.TerminalOuPessoa)]
    [HttpGet("api/cashback/carteiras/{clienteId:guid}/extrato")]
    public async Task<IActionResult> Extrato(
        Guid clienteId,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        CancellationToken cancellationToken = default)
    {
        var negado = ExigirConsulta();
        return negado ?? await Executar(async () => Ok(await _servico.ExtratoAsync(Loja(), clienteId, pagina, tamanho, cancellationToken)));
    }

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("api/cashback/simulacoes")]
    public async Task<IActionResult> Simular(SimulacaoCashbackPedido pedido, CancellationToken cancellationToken)
        => await Executar(async () => Ok(await _servico.SimularAsync(Loja(), pedido, cancellationToken)));

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("api/cashback/resgates")]
    public async Task<IActionResult> Reservar(ReservaCashbackPedido pedido, CancellationToken cancellationToken)
    {
        var terminal = Guid.Parse(User.FindFirst("sub")!.Value);
        return await Executar(async () => Ok(await _servico.ReservarAsync(Loja(), terminal, pedido, cancellationToken)));
    }

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("api/cashback/resgates/{id:guid}/confirmar")]
    public async Task<IActionResult> Confirmar(Guid id, ConfirmacaoCashbackPedido pedido, CancellationToken cancellationToken)
        => await Executar(async () => Ok(await _servico.ConfirmarAsync(Loja(), id, pedido.VendaId, cancellationToken)));

    [Authorize(Policy = Politicas.Terminal)]
    [HttpPost("api/cashback/resgates/{id:guid}/cancelar")]
    public async Task<IActionResult> Cancelar(Guid id, CancellationToken cancellationToken)
        => await Executar(async () => Ok(await _servico.CancelarReservaAsync(Loja(), id, cancellationToken)));

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpPost("api/cashback/ajustes")]
    public async Task<IActionResult> Ajustar(AjusteCashbackPedido pedido, CancellationToken cancellationToken)
    {
        var negado = Exigir(Permissao.FidelidadeGerir, "Sem permissão para ajustar cashback.");
        if (negado is not null)
            return negado;
        var usuario = Guid.Parse(User.FindFirst("sub")!.Value);
        return await Executar(async () =>
        {
            await _servico.AjustarAsync(Loja(), usuario, pedido, cancellationToken);
            return Ok();
        });
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpGet("api/cashback/relatorio")]
    public async Task<IActionResult> Relatorio([FromQuery] DateTime de, [FromQuery] DateTime ate, [FromQuery] Guid? lojaId, CancellationToken cancellationToken)
    {
        var negado = ExigirConsulta();
        return negado ?? await Executar(async () => Ok(await _servico.RelatorioAsync(Loja(), de, ate, lojaId, cancellationToken)));
    }

    [Authorize(Policy = Politicas.Pessoa)]
    [HttpGet("api/cashback/conciliacao")]
    public async Task<IActionResult> Conciliacao(CancellationToken cancellationToken)
    {
        var negado = Exigir(Permissao.FidelidadeGerir, "Sem permissão para conciliar cashback.");
        return negado ?? await Executar(async () => Ok(await _servico.ConciliarSaldosAsync(Loja(), cancellationToken)));
    }

    private IActionResult? ExigirConsulta()
        => User.HasClaim(Politicas.ClaimUso, Politicas.UsoTerminal)
            ? null
            : Exigir(Permissao.FidelidadeConsultar, "Sem permissão para consultar a fidelização.");

    private IActionResult? Exigir(string permissao, string mensagem)
        => User.HasClaim("permissao", permissao)
            ? null
            : StatusCode(StatusCodes.Status403Forbidden, new { mensagem });

    private Guid Loja() => Guid.Parse(User.FindFirst("store_id")!.Value);

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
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
