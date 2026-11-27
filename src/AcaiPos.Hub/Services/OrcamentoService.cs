using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Hub.Persistence;
using AcaiPos.Hub.Security;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Services;

public sealed class OrcamentoService
{
    private readonly HubDbContext _db;
    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _configuration;

    public OrcamentoService(HubDbContext db, IHttpClientFactory http, IConfiguration configuration)
    {
        _db = db;
        _http = http;
        _configuration = configuration;
    }

    public async Task<Guid> LojaAsync(CancellationToken cancellationToken)
    {
        var cursor = await _db.Cursores.SingleOrDefaultAsync(item => item.Id == 1, cancellationToken);
        return cursor?.LojaId ?? Guid.Empty;
    }

    public async Task<CatalogoHub> CatalogoAsync(CancellationToken cancellationToken)
    {
        var lojaId = await LojaAsync(cancellationToken);
        var categorias = await _db.Categorias
            .Where(item => item.LojaId == lojaId && item.DeletedAt == null && item.IsActive)
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Name)
            .Select(item => new CategoriaHub
            {
                Id = item.Id,
                Name = item.Name,
                SortOrder = item.SortOrder,
                IsDefault = item.IsDefault,
                IsActive = item.IsActive
            })
            .ToListAsync(cancellationToken);
        var produtosBrutos = await _db.Produtos
            .Where(item => item.LojaId == lojaId && item.DeletedAt == null && item.IsActive)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        var produtos = produtosBrutos.Select(item => new ProdutoHub
        {
            Id = item.Id,
            Name = item.Name,
            Sku = item.Sku,
            Barcode = item.Barcode,
            CategoryIds = LerCategorias(item.CategoryIdsJson),
            SalePrice = item.SalePrice,
            StockQuantity = item.StockQuantity,
            IsActive = item.IsActive,
            ImagemVitrine = item.ImagemVitrine
        }).ToList();
        var formas = await _db.Formas
            .Where(item => item.LojaId == lojaId && item.DeletedAt == null && item.IsEnable)
            .OrderBy(item => item.Ordem)
            .Select(item => new FormaHub
            {
                Id = item.Id,
                Descricao = item.Descricao,
                Ordem = item.Ordem,
                IsEnable = item.IsEnable
            })
            .ToListAsync(cancellationToken);
        return new CatalogoHub { Categorias = categorias, Produtos = produtos, FormasPagamento = formas };
    }

    public async Task<PessoasRecebidas> PessoasAsync(string papel, CancellationToken cancellationToken)
    {
        var lojaId = await LojaAsync(cancellationToken);
        var pessoas = await _db.Pessoas
            .Where(item => item.LojaId == lojaId && item.Papel == papel && item.DeletedAt == null)
            .OrderBy(item => item.Nome)
            .ToListAsync(cancellationToken);
        var ids = pessoas.Select(item => item.Id).ToList();
        var enderecos = ids.Count == 0
            ? []
            : await _db.PessoaEnderecos.Where(item => ids.Contains(item.PessoaId)).ToListAsync(cancellationToken);
        return new PessoasRecebidas
        {
            Pessoas = pessoas.Select(item => MapearPessoa(item, enderecos.Where(endereco => endereco.PessoaId == item.Id))).ToList()
        };
    }

    public async Task<PessoaRemota> GravarClienteAsync(PessoaRemota pedido, CancellationToken cancellationToken)
    {
        string nome = string.Empty;
        string? documento = null;
        string? telefone = null;
        string? telefoneSecundario = null;
        byte[]? foto = null;
        PessoaRegras.Atribuir(
            pedido.Nome,
            pedido.Documento,
            pedido.Telefone,
            pedido.TelefoneSecundario,
            pedido.Foto,
            (n, d, t, t2, f) =>
            {
                nome = n;
                documento = d;
                telefone = t;
                telefoneSecundario = t2;
                foto = f;
            });

        var lojaId = await LojaAsync(cancellationToken);
        if (lojaId == Guid.Empty)
            throw new DomainException("O hub ainda não conhece a loja da inscrição.");

        var id = pedido.Id == Guid.Empty ? Guid.NewGuid() : pedido.Id;
        var atual = await _db.Pessoas.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (atual is not null && atual.Papel != "cliente")
            throw new DomainException("Identificador já usado por outro cadastro.");

        if (atual is null)
        {
            atual = new EspelhoPessoa { Id = id, Papel = "cliente", LojaId = lojaId };
            _db.Pessoas.Add(atual);
        }

        atual.LojaId = lojaId;
        atual.Nome = nome;
        atual.Documento = documento;
        atual.Telefone = telefone;
        atual.TelefoneSecundario = telefoneSecundario;
        atual.Foto = foto;
        atual.DeletedAt = null;
        atual.UpdatedAt = DateTime.UtcNow;
        atual.PendenteEnvio = true;
        await EnderecosPessoa.SubstituirAsync(_db, atual.Id, pedido.Enderecos, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        try
        {
            await EnviarClientesPendentesAsync(cancellationToken);
        }
        catch (Exception)
        {
            // O cliente fica no hub e o ciclo reenvia quando a API voltar.
        }

        var gravados = await _db.PessoaEnderecos.Where(item => item.PessoaId == atual.Id).ToListAsync(cancellationToken);
        return MapearPessoa(atual, gravados);
    }

    public async Task EnviarClientesPendentesAsync(CancellationToken cancellationToken)
    {
        var endereco = _configuration["Hub:EnderecoApi"]?.Trim().TrimEnd('/');
        if (!Guid.TryParse(_configuration["Hub:TerminalId"], out var terminalId) || terminalId == Guid.Empty)
            return;
        var segredo = _configuration["Hub:Segredo"];
        if (string.IsNullOrWhiteSpace(endereco) || string.IsNullOrWhiteSpace(segredo))
            return;

        var pendentes = await _db.Pessoas
            .Where(item => item.Papel == "cliente" && item.PendenteEnvio && item.DeletedAt == null)
            .ToListAsync(cancellationToken);
        if (pendentes.Count == 0)
            return;

        var http = _http.CreateClient(nameof(DescidaNuvem));
        var token = await TokenAsync(http, endereco, terminalId, segredo, cancellationToken);
        if (token is null)
            return;

        foreach (var pessoa in pendentes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{endereco}/api/clientes");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var enderecos = await _db.PessoaEnderecos.Where(item => item.PessoaId == pessoa.Id).ToListAsync(cancellationToken);
            request.Content = JsonContent.Create(MapearPessoa(pessoa, enderecos), options: JsonLote.Opcoes);
            using var resposta = await http.SendAsync(request, cancellationToken);
            if (resposta.IsSuccessStatusCode)
                pessoa.PendenteEnvio = false;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessaoHub> EntrarAsync(string? username, string? pin, CancellationToken cancellationToken)
    {
        var normalizado = username?.Trim().ToLowerInvariant() ?? string.Empty;
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(
            item => item.Username == normalizado && item.DeletedAt == null,
            cancellationToken);
        if (usuario is null || !usuario.IsActive || string.IsNullOrWhiteSpace(pin) || !PinHasher.Verify(pin, usuario.PinHash))
            throw new DomainException("Usuário ou PIN inválido.");

        var papel = Enum.IsDefined(typeof(UserRole), usuario.Papel)
            ? (UserRole)usuario.Papel
            : UserRole.Operator;
        var gravadas = string.IsNullOrWhiteSpace(usuario.Permissoes)
            ? []
            : usuario.Permissoes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var permissoes = PermissoesDoPapel.De(papel)
            .Concat(gravadas)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new SessaoHub
        {
            Id = usuario.Id,
            Nome = usuario.Nome,
            Username = usuario.Username,
            Papel = papel.ToString(),
            Permissoes = permissoes
        };
    }

    public async Task<List<OrcamentoRemoto>> AbertosAsync(DateTime? de, DateTime? ate, CancellationToken cancellationToken)
    {
        var lojaId = await LojaAsync(cancellationToken);
        var consulta = _db.Orcamentos
            .Include(item => item.Itens)
            .Where(item => item.LojaId == lojaId && item.Situacao == SituacaoOrcamento.Aberto);

        if (de is DateTime inicio && ate is DateTime fim)
        {
            var deUtc = DateTime.SpecifyKind(inicio.Date, DateTimeKind.Local).ToUniversalTime();
            var ateUtc = DateTime.SpecifyKind(fim.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            consulta = consulta.Where(item => item.CriadoEm >= deUtc && item.CriadoEm < ateUtc);
        }

        var linhas = await consulta
            .OrderBy(item => item.CriadoEm)
            .ToListAsync(cancellationToken);
        return linhas.Select(Mapear).ToList();
    }

    public async Task<OrcamentoRemoto> GravarAsync(OrcamentoRemoto pedido, CancellationToken cancellationToken)
    {
        var lojaId = await LojaAsync(cancellationToken);
        if (lojaId == Guid.Empty)
            throw new DomainException("O hub ainda não conhece a loja da inscrição.");

        if (pedido.Id != Guid.Empty && await _db.Orcamentos.AnyAsync(item => item.Id == pedido.Id, cancellationToken))
            throw new DomainException("Orçamento já existe.");

        var orcamento = Orcamento.Criar(
            lojaId,
            pedido.ClienteId,
            pedido.ClienteNome,
            pedido.VendedorId,
            pedido.VendedorNome,
            CriarItens(pedido),
            pedido.Id,
            pedido.FormaPagamentoId,
            pedido.FormaPagamentoDescricao);

        _db.Orcamentos.Add(orcamento);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(orcamento);
    }

    public async Task<OrcamentoRemoto> AtualizarAsync(Guid id, OrcamentoRemoto pedido, CancellationToken cancellationToken)
    {
        var orcamento = await _db.Orcamentos.Include(item => item.Itens)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainException("Orçamento não encontrado.");

        var antigos = orcamento.Itens.ToList();
        orcamento.Substituir(
            pedido.ClienteId,
            pedido.ClienteNome,
            pedido.VendedorId,
            pedido.VendedorNome,
            pedido.FormaPagamentoId,
            pedido.FormaPagamentoDescricao,
            CriarItens(pedido));
        _db.RemoveRange(antigos);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(orcamento);
    }

    public async Task<OrcamentoRemoto> AssumirAsync(Guid id, CancellationToken cancellationToken)
    {
        var orcamento = await CarregarAsync(id, cancellationToken);
        orcamento.Assumir();
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(orcamento);
    }

    public async Task<OrcamentoRemoto> LiberarAsync(Guid id, CancellationToken cancellationToken)
    {
        var orcamento = await CarregarAsync(id, cancellationToken);
        orcamento.Liberar();
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(orcamento);
    }

    public async Task<OrcamentoRemoto> EfetivarAsync(Guid id, CancellationToken cancellationToken)
    {
        var orcamento = await CarregarAsync(id, cancellationToken);
        orcamento.Efetivar();
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(orcamento);
    }

    private async Task<Orcamento> CarregarAsync(Guid id, CancellationToken cancellationToken)
        => await _db.Orcamentos.Include(item => item.Itens)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainException("Orçamento não encontrado.");

    private static List<OrcamentoItem> CriarItens(OrcamentoRemoto pedido)
        => pedido.Itens.Select(item => OrcamentoItem.Criar(
            item.ProductId,
            item.ProductName,
            item.ProductSku,
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount)).ToList();

    private static OrcamentoRemoto Mapear(Orcamento orcamento) => new()
    {
        Id = orcamento.Id,
        ClienteId = orcamento.ClienteId,
        ClienteNome = orcamento.ClienteNome,
        VendedorId = orcamento.VendedorId,
        VendedorNome = orcamento.VendedorNome,
        FormaPagamentoId = orcamento.FormaPagamentoId,
        FormaPagamentoDescricao = orcamento.FormaPagamentoDescricao,
        CriadoEm = orcamento.CriadoEm,
        Situacao = orcamento.Situacao.ToString(),
        Itens = orcamento.Itens.Select(item => new ItemOrcamentoRemoto
        {
            ProductId = item.ProductId,
            ProductName = item.ProductName,
            ProductSku = item.ProductSku,
            Quantity = item.Quantity,
            UnitPrice = item.UnitPrice,
            DiscountAmount = item.DiscountAmount
        }).ToList()
    };

    private static PessoaRemota MapearPessoa(EspelhoPessoa pessoa, IEnumerable<EspelhoPessoaEndereco> enderecos) => new()
    {
        Id = pessoa.Id,
        Nome = pessoa.Nome,
        Documento = pessoa.Documento,
        Telefone = pessoa.Telefone,
        TelefoneSecundario = pessoa.TelefoneSecundario,
        Foto = pessoa.Foto,
        Enderecos = pessoa.Papel == "cliente" ? enderecos.Select(EnderecosPessoa.Mapear).ToList() : null,
        UpdatedAt = pessoa.UpdatedAt,
        DeletedAt = pessoa.DeletedAt
    };

    private static List<Guid> LerCategorias(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json, JsonLote.Opcoes) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static async Task<string?> TokenAsync(
        HttpClient http,
        string endereco,
        Guid terminalId,
        string segredo,
        CancellationToken cancellationToken)
    {
        using var resposta = await http.PostAsJsonAsync(
            $"{endereco}/api/tokens",
            new { terminalId, segredo },
            JsonLote.Opcoes,
            cancellationToken);
        if (!resposta.IsSuccessStatusCode)
            return null;

        var corpo = await resposta.Content.ReadFromJsonAsync<TokenCorpo>(JsonLote.Opcoes, cancellationToken);
        return string.IsNullOrWhiteSpace(corpo?.AccessToken) ? null : corpo.AccessToken;
    }

    private sealed record TokenCorpo(string? AccessToken);
}
