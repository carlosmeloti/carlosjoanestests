using AcaiPos.Application.Abstractions;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed record EnderecoClienteDto(
    Guid Id,
    string? Apelido,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    string Cep,
    bool Entrega,
    string? Ibge = null)
{
    public string Rotulo => string.IsNullOrWhiteSpace(Apelido) ? Logradouro : Apelido!;
    public string Texto => ClienteEndereco.MontarTexto(Logradouro, Numero, Complemento, Bairro, Cidade, Uf, Cep);
}

public sealed record PessoaDto(
    Guid Id,
    string Nome,
    string? Documento,
    string? Telefone,
    string? TelefoneSecundario,
    byte[]? Foto,
    decimal Comissao = 0,
    IReadOnlyList<EnderecoClienteDto>? Enderecos = null);

public sealed record PaginaPessoas(IReadOnlyList<PessoaDto> Itens, int Pagina, bool TemProxima);

public sealed class PessoaService
{
    public const int TamanhoPagina = 8;

    private readonly IPosDbContext _db;

    public PessoaService(IPosDbContext db) => _db = db;

    public Task<PaginaPessoas> BuscarClientesAsync(string? termo, int pagina, bool todos = false, CancellationToken cancellationToken = default)
    {
        if (!todos && string.IsNullOrWhiteSpace(termo))
            return Task.FromResult(new PaginaPessoas([], 0, false));

        return Task.FromResult(PaginarClientes(termo, pagina, todos));
    }

    public Task<PaginaPessoas> ListarVendedoresAsync(string? termo, int pagina, CancellationToken cancellationToken = default)
        => Task.FromResult(PaginarVendedores(termo, pagina));

    public async Task<PessoaDto> SalvarClienteAsync(
        Guid? id,
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        IReadOnlyList<EnderecoClienteDto>? enderecos = null,
        CancellationToken cancellationToken = default)
    {
        Cliente pessoa;
        if (id is null || id == Guid.Empty)
        {
            pessoa = Cliente.Criar(nome, documento, telefone, telefoneSecundario, foto);
            _db.Add(pessoa);
        }
        else
        {
            pessoa = _db.Clientes.FirstOrDefault(item => item.Id == id && item.DeletedAt == null)
                ?? throw new DomainException("Cliente não encontrado.");
            pessoa.Atualizar(nome, documento, telefone, telefoneSecundario, foto);
        }

        var gravados = enderecos is null ? LerEnderecos(pessoa.Id) : SubstituirEnderecos(pessoa.Id, enderecos);
        if (InscricaoCompleta())
            SyncOutbox.Enqueue(_db, SyncAggregateType.Cliente, pessoa.Id, SyncOperationKind.Upsert);

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pessoa.Id, pessoa.Nome, pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario, pessoa.Foto, enderecos: gravados);
    }

    public async Task<PessoaDto> SalvarVendedorAsync(
        Guid? id,
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        decimal comissao,
        CancellationToken cancellationToken = default)
    {
        Vendedor pessoa;
        if (id is null || id == Guid.Empty)
        {
            pessoa = Vendedor.Criar(nome, documento, telefone, telefoneSecundario, foto, comissao);
            _db.Add(pessoa);
        }
        else
        {
            pessoa = _db.Vendedores.FirstOrDefault(item => item.Id == id && item.DeletedAt == null)
                ?? throw new DomainException("Vendedor não encontrado.");
            pessoa.Atualizar(nome, documento, telefone, telefoneSecundario, foto, comissao);
        }

        if (InscricaoCompleta())
            SyncOutbox.Enqueue(_db, SyncAggregateType.Vendedor, pessoa.Id, SyncOperationKind.Upsert);

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pessoa.Id, pessoa.Nome, pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario, pessoa.Foto, pessoa.Comissao);
    }

    public PessoaDto? ObterCliente(Guid id)
    {
        var pessoa = _db.Clientes.FirstOrDefault(item => item.Id == id && item.DeletedAt == null);
        return pessoa is null
            ? null
            : Mapear(pessoa.Id, pessoa.Nome, pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario, pessoa.Foto, enderecos: LerEnderecos(pessoa.Id));
    }

    public void Recarregar() => _db.RecarregarCatalogoLocal();

    private bool InscricaoCompleta()
        => _db.InscricoesTerminais.FirstOrDefault()?.Completa == true;

    private PaginaPessoas PaginarClientes(string? termo, int pagina, bool todos)
    {
        pagina = Math.Max(0, pagina);
        var consulta = _db.Clientes.Where(item => item.DeletedAt == null);
        if (!todos && PessoaRegras.EhBuscaDeTelefone(termo))
        {
            var digitos = PessoaRegras.Digitos(termo);
            consulta = consulta.Where(item =>
                (item.Telefone != null && item.Telefone.Contains(digitos))
                || (item.TelefoneSecundario != null && item.TelefoneSecundario.Contains(digitos))
                || (item.Documento != null && item.Documento.Contains(digitos)));
        }
        else if (!todos)
        {
            var nome = (termo ?? string.Empty).Trim().ToLowerInvariant();
            consulta = consulta.Where(item => item.Nome.ToLower().Contains(nome));
        }

        var itens = consulta.OrderBy(item => item.Nome).Skip(pagina * TamanhoPagina).Take(TamanhoPagina + 1).ToList();
        var temProxima = itens.Count > TamanhoPagina;
        var paginaItens = itens.Take(TamanhoPagina).ToList();
        var enderecos = LerEnderecos(paginaItens.Select(item => item.Id));
        return new PaginaPessoas(
            paginaItens.Select(item => Mapear(
                item.Id,
                item.Nome,
                item.Documento,
                item.Telefone,
                item.TelefoneSecundario,
                item.Foto,
                enderecos: enderecos.Where(endereco => endereco.ClienteId == item.Id).Select(ParaDto).ToList())).ToList(),
            pagina,
            temProxima);
    }

    private PaginaPessoas PaginarVendedores(string? termo, int pagina)
    {
        pagina = Math.Max(0, pagina);
        var texto = (termo ?? string.Empty).Trim().ToLowerInvariant();
        var digitos = PessoaRegras.Digitos(termo);
        var consulta = _db.Vendedores.Where(item => item.DeletedAt == null);
        if (texto.Length > 0)
        {
            consulta = consulta.Where(item =>
                item.Nome.ToLower().Contains(texto)
                || (digitos.Length > 0 && (
                    (item.Documento != null && item.Documento.Contains(digitos))
                    || (item.Telefone != null && item.Telefone.Contains(digitos))
                    || (item.TelefoneSecundario != null && item.TelefoneSecundario.Contains(digitos)))));
        }

        var itens = consulta.OrderBy(item => item.Nome).Skip(pagina * TamanhoPagina).Take(TamanhoPagina + 1).ToList();
        var temProxima = itens.Count > TamanhoPagina;
        return new PaginaPessoas(
            itens.Take(TamanhoPagina).Select(item => Mapear(item.Id, item.Nome, item.Documento, item.Telefone, item.TelefoneSecundario, item.Foto, item.Comissao)).ToList(),
            pagina,
            temProxima);
    }

    private IReadOnlyList<EnderecoClienteDto> SubstituirEnderecos(Guid clienteId, IReadOnlyList<EnderecoClienteDto> enderecos)
    {
        var atuais = _db.EnderecosCliente.Where(item => item.ClienteId == clienteId).ToList();
        var criados = enderecos.Select(item => ClienteEndereco.Criar(
            clienteId,
            item.Id == Guid.Empty ? null : item.Id,
            item.Apelido,
            item.Logradouro,
            item.Numero,
            item.Complemento,
            item.Bairro,
            item.Cidade,
            item.Uf,
            item.Cep,
            item.Entrega,
            item.Ibge)).ToList();
        ClienteEndereco.UmaEntrega(criados);
        var mantidos = criados.Select(item => item.Id).ToHashSet();
        foreach (var atual in atuais.Where(item => !mantidos.Contains(item.Id)))
            _db.Remove(atual);
        foreach (var criado in criados)
        {
            var atual = atuais.FirstOrDefault(item => item.Id == criado.Id);
            if (atual is null)
                _db.Add(criado);
            else
                atual.CopiarDe(criado);
        }

        return criados.Select(ParaDto).ToList();
    }

    private IReadOnlyList<EnderecoClienteDto> LerEnderecos(Guid clienteId)
        => LerEnderecos([clienteId]).Select(ParaDto).ToList();

    private List<ClienteEndereco> LerEnderecos(IEnumerable<Guid> clientes)
    {
        var ids = clientes.Distinct().ToList();
        return ids.Count == 0
            ? []
            : _db.EnderecosCliente.Where(item => ids.Contains(item.ClienteId)).ToList();
    }

    private static EnderecoClienteDto ParaDto(ClienteEndereco item)
        => new(item.Id, item.Apelido, item.Logradouro, item.Numero, item.Complemento, item.Bairro, item.Cidade, item.Uf, item.Cep, item.Entrega, item.Ibge);

    private static PessoaDto Mapear(
        Guid id,
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        decimal comissao = 0,
        IReadOnlyList<EnderecoClienteDto>? enderecos = null)
        => new(id, nome, documento, telefone, telefoneSecundario, foto, comissao, enderecos);
}
