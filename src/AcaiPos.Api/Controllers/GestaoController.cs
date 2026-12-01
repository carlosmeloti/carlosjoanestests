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
[Route("api/gestao")]
[Tags("Gestão")]
public sealed class GestaoController : ControllerBase
{
    private readonly GestaoCadastroService _servico;
    private readonly EtiquetaGestaoService _etiquetas;

    public GestaoController(GestaoCadastroService servico, EtiquetaGestaoService etiquetas)
    {
        _servico = servico;
        _etiquetas = etiquetas;
    }

    [HttpGet("categorias")]
    [EndpointSummary("Lista uma página das categorias da empresa da loja do token.")]
    public Task<IActionResult> ListarCategorias(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        [FromQuery] string? termo = null,
        [FromQuery] string? campo = null,
        CancellationToken cancellationToken = default)
        => Executar(async () => Ok(await _servico.ListarCategoriasAsync(Loja(), pagina, tamanho, termo, campo, cancellationToken)));

    [HttpPost("categorias")]
    [EndpointSummary("Cria uma categoria na empresa da loja do token.")]
    public Task<IActionResult> CriarCategoria(CategoriaGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.CriarCategoriaAsync(Loja(), pedido, cancellationToken)));

    [HttpPut("categorias/{id:guid}")]
    [EndpointSummary("Atualiza uma categoria da empresa da loja do token.")]
    public Task<IActionResult> AtualizarCategoria(Guid id, CategoriaGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.AtualizarCategoriaAsync(Loja(), id, pedido, cancellationToken)));

    [HttpGet("produtos")]
    [EndpointSummary("Lista uma página dos produtos da empresa com preço e saldo da loja do token.")]
    public Task<IActionResult> ListarProdutos(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        [FromQuery] string? termo = null,
        [FromQuery] string? campo = null,
        CancellationToken cancellationToken = default)
        => Executar(async () => Ok(await _servico.ListarProdutosAsync(Loja(), pagina, tamanho, termo, campo, cancellationToken)));

    [HttpPost("produtos")]
    [EndpointSummary("Cria um produto da empresa e o preço da loja do token.")]
    public Task<IActionResult> CriarProduto(ProdutoGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.CriarProdutoAsync(Loja(), pedido, cancellationToken)));

    [HttpPut("produtos/{id:guid}")]
    [EndpointSummary("Atualiza o mestre do produto e o preço da loja do token.")]
    public Task<IActionResult> AtualizarProduto(Guid id, ProdutoGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.AtualizarProdutoAsync(Loja(), id, pedido, cancellationToken)));

    [HttpGet("produtos/{id:guid}/imagens")]
    [EndpointSummary("Lista as imagens vivas do produto da empresa da loja do token.")]
    public Task<IActionResult> ListarImagens(Guid id, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.ListarImagensAsync(Loja(), id, cancellationToken)));

    [HttpPut("produtos/{id:guid}/imagens")]
    [EndpointSummary("Substitui as imagens do produto. A lista enviada é o conjunto completo.")]
    public Task<IActionResult> SalvarImagens(Guid id, ImagensProdutoGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.SalvarImagensAsync(Loja(), id, pedido, cancellationToken)));

    [HttpGet("clientes")]
    [EndpointSummary("Lista uma página dos clientes da empresa da loja do token.")]
    public Task<IActionResult> ListarClientes(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        [FromQuery] string? termo = null,
        [FromQuery] string? campo = null,
        CancellationToken cancellationToken = default)
        => Executar(async () => Ok(await _servico.ListarClientesAsync(Loja(), pagina, tamanho, termo, campo, cancellationToken)));

    [HttpPost("clientes")]
    [EndpointSummary("Cria um cliente na empresa da loja do token.")]
    public Task<IActionResult> CriarCliente(ClienteGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.CriarClienteAsync(Loja(), pedido, cancellationToken)));

    [HttpPut("clientes/{id:guid}")]
    [EndpointSummary("Atualiza um cliente da empresa da loja do token.")]
    public Task<IActionResult> AtualizarCliente(Guid id, ClienteGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.AtualizarClienteAsync(Loja(), id, pedido, cancellationToken)));

    [HttpGet("fornecedores")]
    [EndpointSummary("Lista uma página dos fornecedores da empresa da loja do token.")]
    public Task<IActionResult> ListarFornecedores(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = ConsultaPagina.TamanhoPadrao,
        [FromQuery] string? termo = null,
        [FromQuery] string? campo = null,
        CancellationToken cancellationToken = default)
        => Executar(async () => Ok(await _servico.ListarFornecedoresAsync(Loja(), pagina, tamanho, termo, campo, cancellationToken)));

    [HttpPost("fornecedores")]
    [EndpointSummary("Cria um fornecedor na empresa da loja do token.")]
    public Task<IActionResult> CriarFornecedor(FornecedorGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.CriarFornecedorAsync(Loja(), pedido, cancellationToken)));

    [HttpPut("fornecedores/{id:guid}")]
    [EndpointSummary("Atualiza um fornecedor da empresa. O CNPJ não muda.")]
    public Task<IActionResult> AtualizarFornecedor(Guid id, FornecedorGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.AtualizarFornecedorAsync(Loja(), id, pedido, cancellationToken)));

    [HttpGet("logo")]
    [EndpointSummary("Lê a logo da loja do token. Sem logo gravada, devolve vazio.")]
    public async Task<IActionResult> ObterLogo(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _servico.ObterLogoAsync(Loja(), cancellationToken));
        }
        catch (Exception ex) when (ex is RecusaApiException or DomainException)
        {
            var recusa = ex as RecusaApiException;
            return StatusCode(recusa?.StatusCode ?? StatusCodes.Status400BadRequest, new { mensagem = ex.Message });
        }
    }

    [HttpPut("logo")]
    [EndpointSummary("Grava a logo da loja do token. Corpo vazio remove a imagem.")]
    public Task<IActionResult> SalvarLogo(LogoGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.SalvarLogoAsync(Loja(), pedido, cancellationToken)));

    [HttpGet("etiquetas")]
    [EndpointSummary("Lista os modelos de etiqueta da loja do token.")]
    public Task<IActionResult> ListarEtiquetas(CancellationToken cancellationToken)
        => Executar(async () => Ok(await _etiquetas.ListarAsync(Loja(), cancellationToken)));

    [HttpPost("etiquetas")]
    [EndpointSummary("Cria um modelo de etiqueta na loja do token.")]
    public Task<IActionResult> CriarEtiqueta(ModeloEtiquetaGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _etiquetas.CriarAsync(Loja(), pedido, cancellationToken)));

    [HttpPut("etiquetas/{id:guid}")]
    [EndpointSummary("Atualiza um modelo de etiqueta da loja do token.")]
    public Task<IActionResult> AtualizarEtiqueta(Guid id, ModeloEtiquetaGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _etiquetas.AtualizarAsync(Loja(), id, pedido, cancellationToken)));

    [HttpDelete("etiquetas/{id:guid}")]
    [EndpointSummary("Exclui um modelo de etiqueta da loja do token.")]
    public Task<IActionResult> ExcluirEtiqueta(Guid id, CancellationToken cancellationToken)
        => Executar(async () =>
        {
            await _etiquetas.ExcluirAsync(Loja(), id, cancellationToken);
            return Ok(new { mensagem = "Etiqueta excluída." });
        });

    [HttpGet("fiscal")]
    [EndpointSummary("Lê o CRT, as alíquotas da empresa e o EAN padrão da loja.")]
    public Task<IActionResult> ObterFiscal(CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.ObterFiscalAsync(Loja(), cancellationToken)));

    [HttpPut("fiscal")]
    [EndpointSummary("Grava o CRT e as alíquotas da empresa. Com EAN 8 ou 13, grava o padrão da loja.")]
    public Task<IActionResult> SalvarFiscal(FiscalGestao pedido, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.SalvarFiscalAsync(Loja(), pedido, cancellationToken)));

    [HttpPost("ean")]
    [EndpointSummary("Reserva o próximo EAN interno da empresa. Sem tipo, usa o padrão da loja.")]
    public Task<IActionResult> ReservarEan([FromQuery] int? tipo, CancellationToken cancellationToken)
        => Executar(async () => Ok(await _servico.ReservarEanAsync(Loja(), tipo, cancellationToken)));

    private IActionResult? Exigir()
        => User.HasClaim("permissao", Permissao.CatalogoGerir)
            ? null
            : StatusCode(StatusCodes.Status403Forbidden, new { mensagem = "Sem permissão para gerir o cadastro." });

    private Guid Loja() => Guid.Parse(User.FindFirst("store_id")!.Value);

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
