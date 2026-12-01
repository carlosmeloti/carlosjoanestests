using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcaiPos.Management.Services;

public sealed class ApiGestao
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<SessaoRemota> EntrarAsync(string endereco, string username, string senha, CancellationToken cancellationToken = default)
    {
        using var resposta = await _http.PostAsJsonAsync(
            endereco.Trim().TrimEnd('/') + "/api/sessoes",
            new { username, senha },
            Json,
            cancellationToken);
        if (resposta.IsSuccessStatusCode)
        {
            var sessao = await resposta.Content.ReadFromJsonAsync<SessaoRemota>(Json, cancellationToken);
            return sessao ?? throw new InvalidOperationException("A API não devolveu a sessão.");
        }

        throw new InvalidOperationException(await MensagemAsync(resposta, "Usuário ou senha inválidos.", cancellationToken));
    }

    public Task<PaginaConsulta<UsuarioGestaoItem>> ListarUsuariosAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<UsuarioGestaoItem>>(
            sessao,
            HttpMethod.Get,
            Consulta("/api/usuarios", pagina, tamanho, termo, campo),
            null,
            cancellationToken,
            "Não foi possível listar os usuários.");

    public async Task SalvarAsync(
        SessaoAtual sessao,
        Guid? id,
        string nome,
        string username,
        string papel,
        string? pin,
        string? senha,
        bool ativo,
        CancellationToken cancellationToken = default)
    {
        var corpo = new
        {
            nome,
            username,
            papel,
            pin = string.IsNullOrWhiteSpace(pin) ? null : pin,
            senha = string.IsNullOrWhiteSpace(senha) ? null : senha,
            isActive = ativo
        };
        using var pedido = new HttpRequestMessage(
            id is null ? HttpMethod.Post : HttpMethod.Put,
            sessao.EnderecoApi + (id is null ? "/api/usuarios" : "/api/usuarios/" + id))
        {
            Content = JsonContent.Create(corpo, options: Json)
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "Não foi possível gravar o usuário.", cancellationToken));
    }

    public async Task<ProgramaFidelidade> ObterProgramaAsync(SessaoAtual sessao, CancellationToken cancellationToken = default)
        => await LerAsync<ProgramaFidelidade>(sessao, HttpMethod.Get, "/api/cashback/programa", null, cancellationToken);

    public async Task<ProgramaFidelidade> SalvarProgramaAsync(SessaoAtual sessao, ProgramaFidelidade programa, CancellationToken cancellationToken = default)
        => await LerAsync<ProgramaFidelidade>(sessao, HttpMethod.Put, "/api/cashback/programa", programa, cancellationToken);

    public Task<PaginaConsulta<ClienteFidelidade>> BuscarClientesAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<ClienteFidelidade>>(
            sessao,
            HttpMethod.Get,
            Consulta("/api/cashback/clientes", pagina, tamanho, termo, null),
            null,
            cancellationToken);

    public async Task<CarteiraFidelidade> ConsultarCarteiraAsync(SessaoAtual sessao, Guid clienteId, CancellationToken cancellationToken = default)
        => await LerAsync<CarteiraFidelidade>(sessao, HttpMethod.Get, "/api/cashback/carteiras/" + clienteId, null, cancellationToken);

    public Task<ExtratoFidelidade> ExtratoAsync(
        SessaoAtual sessao,
        Guid clienteId,
        int pagina,
        int tamanho,
        CancellationToken cancellationToken = default)
        => LerAsync<ExtratoFidelidade>(
            sessao,
            HttpMethod.Get,
            "/api/cashback/carteiras/" + clienteId + "/extrato?pagina=" + pagina + "&tamanho=" + tamanho,
            null,
            cancellationToken);

    public async Task AjustarAsync(SessaoAtual sessao, Guid clienteId, decimal valor, string motivo, CancellationToken cancellationToken = default)
        => await LerAsync<object>(sessao, HttpMethod.Post, "/api/cashback/ajustes", new { clienteId, valor, motivo }, cancellationToken);

    public async Task<RelatorioFidelidade> RelatorioAsync(SessaoAtual sessao, DateTime de, DateTime ate, CancellationToken cancellationToken = default)
        => await LerAsync<RelatorioFidelidade>(
            sessao,
            HttpMethod.Get,
            $"/api/cashback/relatorio?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}",
            null,
            cancellationToken);

    public Task<PreviaNota> PreviaNotaAsync(SessaoAtual sessao, string xml, CancellationToken cancellationToken = default)
        => LerAsync<PreviaNota>(sessao, HttpMethod.Post, "/api/entradas-nfe/previa", new { xml }, cancellationToken, "Não foi possível ler a nota.");

    public Task<List<ProdutoBuscaNota>> BuscarProdutosNotaAsync(SessaoAtual sessao, string termo, string cnpj, CancellationToken cancellationToken = default)
        => LerAsync<List<ProdutoBuscaNota>>(
            sessao,
            HttpMethod.Get,
            "/api/entradas-nfe/produtos?termo=" + Uri.EscapeDataString(termo) + "&cnpj=" + Uri.EscapeDataString(cnpj),
            null,
            cancellationToken,
            "Não foi possível buscar o produto.");

    public Task<ConfirmacaoNota> ConfirmarNotaAsync(SessaoAtual sessao, object corpo, CancellationToken cancellationToken = default)
        => LerAsync<ConfirmacaoNota>(sessao, HttpMethod.Post, "/api/entradas-nfe", corpo, cancellationToken, "Não foi possível receber a nota.");

    public Task<MensagemNota> CancelarNotaAsync(SessaoAtual sessao, Guid entradaId, CancellationToken cancellationToken = default)
        => LerAsync<MensagemNota>(sessao, HttpMethod.Post, "/api/entradas-nfe/" + entradaId + "/cancelamento", null, cancellationToken, "Não foi possível cancelar o recebimento.");

    public Task<PaginaConsulta<CategoriaGestao>> ListarCategoriasAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<CategoriaGestao>>(sessao, HttpMethod.Get, Consulta("/api/gestao/categorias", pagina, tamanho, termo, campo), null, cancellationToken, "Não foi possível listar as categorias.");

    public Task<CategoriaGestao> SalvarCategoriaAsync(SessaoAtual sessao, Guid? id, CategoriaGestao corpo, CancellationToken cancellationToken = default)
        => SalvarAsync<CategoriaGestao>(sessao, "/api/gestao/categorias", id, corpo, cancellationToken, "Não foi possível gravar a categoria.");

    public Task<PaginaConsulta<ProdutoGestao>> ListarProdutosAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<ProdutoGestao>>(sessao, HttpMethod.Get, Consulta("/api/gestao/produtos", pagina, tamanho, termo, campo), null, cancellationToken, "Não foi possível listar os produtos.");

    public Task<ProdutoGestao> SalvarProdutoAsync(SessaoAtual sessao, Guid? id, ProdutoGestao corpo, CancellationToken cancellationToken = default)
        => SalvarAsync<ProdutoGestao>(sessao, "/api/gestao/produtos", id, corpo, cancellationToken, "Não foi possível gravar o produto.");

    public Task<ImagensProdutoGestao> ObterImagensAsync(SessaoAtual sessao, Guid produtoId, CancellationToken cancellationToken = default)
        => LerAsync<ImagensProdutoGestao>(sessao, HttpMethod.Get, "/api/gestao/produtos/" + produtoId + "/imagens", null, cancellationToken, "Não foi possível ler as imagens do produto.");

    public Task<ImagensProdutoGestao> SalvarImagensAsync(SessaoAtual sessao, Guid produtoId, ImagensProdutoGestao corpo, CancellationToken cancellationToken = default)
        => LerAsync<ImagensProdutoGestao>(sessao, HttpMethod.Put, "/api/gestao/produtos/" + produtoId + "/imagens", corpo, cancellationToken, "Não foi possível gravar as imagens do produto.");

    public Task<ListaEtiquetasGestao> ListarEtiquetasAsync(SessaoAtual sessao, CancellationToken cancellationToken = default)
        => LerAsync<ListaEtiquetasGestao>(sessao, HttpMethod.Get, "/api/gestao/etiquetas", null, cancellationToken, "Não foi possível listar as etiquetas.");

    public Task<ModeloEtiquetaGestao> SalvarEtiquetaAsync(SessaoAtual sessao, Guid? id, ModeloEtiquetaGestao corpo, CancellationToken cancellationToken = default)
        => SalvarAsync<ModeloEtiquetaGestao>(sessao, "/api/gestao/etiquetas", id, corpo, cancellationToken, "Não foi possível gravar a etiqueta.");

    public async Task ExcluirEtiquetaAsync(SessaoAtual sessao, Guid id, CancellationToken cancellationToken = default)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Delete, sessao.EnderecoApi + "/api/gestao/etiquetas/" + id);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, "Não foi possível excluir a etiqueta.", cancellationToken));
    }

    public Task<LogoGestao> ObterLogoAsync(SessaoAtual sessao, CancellationToken cancellationToken = default)
        => LerAsync<LogoGestao>(sessao, HttpMethod.Get, "/api/gestao/logo", null, cancellationToken, "Não foi possível ler a logo da loja.");

    public Task<LogoGestao> SalvarLogoAsync(SessaoAtual sessao, string? logo, CancellationToken cancellationToken = default)
        => LerAsync<LogoGestao>(sessao, HttpMethod.Put, "/api/gestao/logo", new LogoGestao { Logo = logo }, cancellationToken, "Não foi possível gravar a logo da loja.");

    public Task<FiscalGestao> ObterFiscalAsync(SessaoAtual sessao, CancellationToken cancellationToken = default)
        => LerAsync<FiscalGestao>(sessao, HttpMethod.Get, "/api/gestao/fiscal", null, cancellationToken, "Não foi possível ler a área fiscal.");

    public Task<FiscalGestao> SalvarFiscalAsync(SessaoAtual sessao, FiscalGestao corpo, CancellationToken cancellationToken = default)
        => LerAsync<FiscalGestao>(sessao, HttpMethod.Put, "/api/gestao/fiscal", corpo, cancellationToken, "Não foi possível gravar a área fiscal.");

    public Task<EanGestao> ReservarEanAsync(SessaoAtual sessao, int? tipo, CancellationToken cancellationToken = default)
    {
        var caminho = tipo is int valor ? "/api/gestao/ean?tipo=" + valor : "/api/gestao/ean";
        return LerAsync<EanGestao>(sessao, HttpMethod.Post, caminho, null, cancellationToken, "Não foi possível gerar o código de barras.");
    }

    public Task<PaginaConsulta<ClienteGestao>> ListarClientesAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<ClienteGestao>>(sessao, HttpMethod.Get, Consulta("/api/gestao/clientes", pagina, tamanho, termo, campo), null, cancellationToken, "Não foi possível listar os clientes.");

    public Task<ClienteGestao> SalvarClienteAsync(SessaoAtual sessao, Guid? id, ClienteGestao corpo, CancellationToken cancellationToken = default)
        => SalvarAsync<ClienteGestao>(sessao, "/api/gestao/clientes", id, corpo, cancellationToken, "Não foi possível gravar o cliente.");

    public Task<PaginaConsulta<FornecedorGestao>> ListarFornecedoresAsync(
        SessaoAtual sessao,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken = default)
        => LerAsync<PaginaConsulta<FornecedorGestao>>(sessao, HttpMethod.Get, Consulta("/api/gestao/fornecedores", pagina, tamanho, termo, campo), null, cancellationToken, "Não foi possível listar os fornecedores.");

    public Task<FornecedorGestao> SalvarFornecedorAsync(SessaoAtual sessao, Guid? id, FornecedorGestao corpo, CancellationToken cancellationToken = default)
        => SalvarAsync<FornecedorGestao>(sessao, "/api/gestao/fornecedores", id, corpo, cancellationToken, "Não foi possível gravar o fornecedor.");

    private static string Consulta(string caminho, int pagina, int tamanho, string? termo, string? campo)
    {
        var texto = caminho + "?pagina=" + pagina + "&tamanho=" + tamanho;
        if (!string.IsNullOrWhiteSpace(termo))
            texto += "&termo=" + Uri.EscapeDataString(termo);
        if (!string.IsNullOrWhiteSpace(campo))
            texto += "&campo=" + Uri.EscapeDataString(campo);
        return texto;
    }

    private Task<T> SalvarAsync<T>(SessaoAtual sessao, string caminho, Guid? id, object corpo, CancellationToken cancellationToken, string fallback)
        => LerAsync<T>(
            sessao,
            id is null ? HttpMethod.Post : HttpMethod.Put,
            id is null ? caminho : caminho + "/" + id,
            corpo,
            cancellationToken,
            fallback);

    private Task<T> LerAsync<T>(SessaoAtual sessao, HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
        => LerAsync<T>(sessao, metodo, caminho, corpo, cancellationToken, "Não foi possível consultar a fidelização.");

    private async Task<T> LerAsync<T>(SessaoAtual sessao, HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken, string fallback)
    {
        using var pedido = new HttpRequestMessage(metodo, sessao.EnderecoApi + caminho);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        if (corpo is not null)
            pedido.Content = JsonContent.Create(corpo, options: Json);
        using var resposta = await _http.SendAsync(pedido, cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await MensagemAsync(resposta, fallback, cancellationToken));
        if (typeof(T) == typeof(object))
            return default!;
        var lido = await resposta.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
        return lido ?? throw new InvalidOperationException(fallback);
    }

    private static async Task<string> MensagemAsync(HttpResponseMessage resposta, string fallback, CancellationToken cancellationToken)
    {
        if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
            return "Muitas tentativas. Espere um minuto.";

        try
        {
            var erro = await resposta.Content.ReadFromJsonAsync<ErroApi>(Json, cancellationToken);
            if (!string.IsNullOrWhiteSpace(erro?.Mensagem))
                return erro.Mensagem;
        }
        catch (JsonException)
        {
        }

        if (resposta.StatusCode == HttpStatusCode.Unauthorized)
            return "Usuário ou senha inválidos.";
        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return "A API em uso não tem esta função. Publique a versão atual da API.";
        return fallback;
    }

    private sealed class ErroApi
    {
        public string? Mensagem { get; set; }
    }
}
