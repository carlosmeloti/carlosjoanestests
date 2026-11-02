using AcaiPos.Application.Abstractions;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed record PessoaDto(
    Guid Id,
    string Nome,
    string? Documento,
    string? Telefone,
    string? TelefoneSecundario,
    byte[]? Foto);

public sealed record PaginaPessoas(IReadOnlyList<PessoaDto> Itens, int Pagina, bool TemProxima);

public sealed class PessoaService
{
    public const int TamanhoPagina = 8;

    private readonly IPosDbContext _db;

    public PessoaService(IPosDbContext db) => _db = db;

    public Task<PaginaPessoas> BuscarClientesAsync(string? termo, int pagina, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(termo))
            return Task.FromResult(new PaginaPessoas([], 0, false));

        return Task.FromResult(PaginarClientes(termo, pagina));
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

        if (InscricaoCompleta())
            SyncOutbox.Enqueue(_db, SyncAggregateType.Cliente, pessoa.Id, SyncOperationKind.Upsert);

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pessoa.Id, pessoa.Nome, pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario, pessoa.Foto);
    }

    public async Task<PessoaDto> SalvarVendedorAsync(
        Guid? id,
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        CancellationToken cancellationToken = default)
    {
        Vendedor pessoa;
        if (id is null || id == Guid.Empty)
        {
            pessoa = Vendedor.Criar(nome, documento, telefone, telefoneSecundario, foto);
            _db.Add(pessoa);
        }
        else
        {
            pessoa = _db.Vendedores.FirstOrDefault(item => item.Id == id && item.DeletedAt == null)
                ?? throw new DomainException("Vendedor não encontrado.");
            pessoa.Atualizar(nome, documento, telefone, telefoneSecundario, foto);
        }

        if (InscricaoCompleta())
            SyncOutbox.Enqueue(_db, SyncAggregateType.Vendedor, pessoa.Id, SyncOperationKind.Upsert);

        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(pessoa.Id, pessoa.Nome, pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario, pessoa.Foto);
    }

    public void Recarregar() => _db.RecarregarCatalogoLocal();

    private bool InscricaoCompleta()
        => _db.InscricoesTerminais.FirstOrDefault()?.Completa == true;

    private PaginaPessoas PaginarClientes(string termo, int pagina)
    {
        pagina = Math.Max(0, pagina);
        var texto = termo.Trim().ToLowerInvariant();
        var digitos = PessoaRegras.Digitos(termo);
        var consulta = _db.Clientes.Where(item => item.DeletedAt == null && (
            item.Nome.ToLower().Contains(texto)
            || (digitos.Length > 0 && (
                (item.Documento != null && item.Documento.Contains(digitos))
                || (item.Telefone != null && item.Telefone.Contains(digitos))
                || (item.TelefoneSecundario != null && item.TelefoneSecundario.Contains(digitos))))));

        var itens = consulta.OrderBy(item => item.Nome).Skip(pagina * TamanhoPagina).Take(TamanhoPagina + 1).ToList();
        var temProxima = itens.Count > TamanhoPagina;
        return new PaginaPessoas(
            itens.Take(TamanhoPagina).Select(item => Mapear(item.Id, item.Nome, item.Documento, item.Telefone, item.TelefoneSecundario, item.Foto)).ToList(),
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
            itens.Take(TamanhoPagina).Select(item => Mapear(item.Id, item.Nome, item.Documento, item.Telefone, item.TelefoneSecundario, item.Foto)).ToList(),
            pagina,
            temProxima);
    }

    private static PessoaDto Mapear(Guid id, string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
        => new(id, nome, documento, telefone, telefoneSecundario, foto);
}
