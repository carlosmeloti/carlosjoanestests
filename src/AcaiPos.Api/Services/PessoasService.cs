using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class PessoasService
{
    private readonly CentralDbContext _db;

    public PessoasService(CentralDbContext db) => _db = db;

    public Task<PessoaPedido> UpsertClienteAsync(Guid lojaId, PessoaPedido pedido, CancellationToken cancellationToken)
        => UpsertAsync(lojaId, pedido, _db.Clientes, cancellationToken);

    public Task<PessoaPedido> UpsertVendedorAsync(Guid lojaId, PessoaPedido pedido, CancellationToken cancellationToken)
        => UpsertAsync(lojaId, pedido, _db.Vendedores, cancellationToken);

    public Task<PessoasRemotas> ObterClientesAsync(Guid lojaId, DateTime? desde, CancellationToken cancellationToken)
        => ObterAsync(lojaId, desde, _db.Clientes, cancellationToken);

    public Task<PessoasRemotas> ObterVendedoresAsync(Guid lojaId, DateTime? desde, CancellationToken cancellationToken)
        => ObterAsync(lojaId, desde, _db.Vendedores, cancellationToken);

    private async Task<PessoaPedido> UpsertAsync<T>(
        Guid lojaId,
        PessoaPedido pedido,
        DbSet<T> conjunto,
        CancellationToken cancellationToken)
        where T : AuditableEntity
    {
        if (lojaId == Guid.Empty || pedido.Id == Guid.Empty)
            throw new RecusaApiException("Loja e identificador são obrigatórios.");

        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var quando = pedido.UpdatedAt ?? DateTime.UtcNow;
        var atual = await conjunto.FirstOrDefaultAsync(item => item.Id == pedido.Id, cancellationToken);
        if (atual is not null && EmpresaDe(atual) != empresaId)
            throw new RecusaApiException("Pessoa pertence a outra empresa.");

        if (atual is not null && atual.UpdatedAt.Ticks >= quando.Ticks)
            return Mapear(atual, lojaId);

        if (typeof(T) == typeof(Cliente))
            await RecusarDocumentoRepetidoAsync(empresaId, pedido, cancellationToken);

        if (atual is null)
        {
            atual = Criar<T>(pedido);
            conjunto.Add(atual);
        }

        Aplicar(atual, pedido, quando);
        _db.Entry(atual).Property("EmpresaId").CurrentValue = empresaId;
        if (atual is Cliente cliente)
            SubstituirEnderecos(cliente.Id, pedido.Enderecos);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(atual, lojaId);
    }

    private async Task<PessoasRemotas> ObterAsync<T>(
        Guid lojaId,
        DateTime? desde,
        IQueryable<T> origem,
        CancellationToken cancellationToken)
        where T : AuditableEntity
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var pessoas = await origem
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId)
            .Where(item => desde == null || EF.Property<DateTime>(item, "UpdatedAt") > desde || EF.Property<DateTime?>(item, "DeletedAt") > desde)
            .ToListAsync(cancellationToken);

        var respostas = pessoas.Select(item => Mapear(item, lojaId)).ToList();
        var clientes = pessoas.OfType<Cliente>().Select(item => item.Id).ToList();
        if (clientes.Count > 0)
        {
            var enderecos = await _db.EnderecosCliente
                .Where(item => clientes.Contains(item.ClienteId))
                .ToListAsync(cancellationToken);
            foreach (var pessoa in respostas.Where(item => clientes.Contains(item.Id)))
                pessoa.Enderecos = enderecos.Where(item => item.ClienteId == pessoa.Id).Select(MapearEndereco).ToList();
        }

        return new PessoasRemotas { Pessoas = respostas };
    }

    private void SubstituirEnderecos(Guid clienteId, List<EnderecoPedido>? enderecos)
    {
        if (enderecos is null)
            return;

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
            _db.EnderecosCliente.Remove(atual);
        foreach (var criado in criados)
        {
            var atual = atuais.FirstOrDefault(item => item.Id == criado.Id);
            if (atual is null)
                _db.EnderecosCliente.Add(criado);
            else
                atual.CopiarDe(criado);
        }
    }

    private static EnderecoPedido MapearEndereco(ClienteEndereco item) => new()
    {
        Id = item.Id,
        Apelido = item.Apelido,
        Logradouro = item.Logradouro,
        Numero = item.Numero,
        Complemento = item.Complemento,
        Bairro = item.Bairro,
        Cidade = item.Cidade,
        Uf = item.Uf,
        Cep = item.Cep,
        Ibge = item.Ibge,
        Entrega = item.Entrega
    };

    private static T Criar<T>(PessoaPedido pedido) where T : AuditableEntity
    {
        object criada = typeof(T) == typeof(Cliente)
            ? Cliente.Criar(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto)
            : Vendedor.Criar(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto, pedido.Comissao);
        ((Entity)criada).AdotarId(pedido.Id);
        return (T)criada;
    }

    private static void Aplicar<T>(T atual, PessoaPedido pedido, DateTime quando) where T : AuditableEntity
    {
        if (atual is Cliente cliente)
        {
            cliente.AplicarCentral(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto, quando, pedido.DeletedAt);
            return;
        }

        ((Vendedor)(object)atual).AplicarCentral(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto, quando, pedido.DeletedAt, pedido.Comissao);
    }

    private async Task RecusarDocumentoRepetidoAsync(Guid empresaId, PessoaPedido pedido, CancellationToken cancellationToken)
    {
        var documento = PessoaRegras.Documento(pedido.Documento);
        if (documento is null)
            return;

        var repetido = await _db.Clientes.AnyAsync(
            item => item.Id != pedido.Id
                && item.Documento == documento
                && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);
        if (repetido)
            throw new RecusaApiException("Documento já cadastrado.", StatusCodes.Status409Conflict);
    }

    private Guid EmpresaDe<T>(T atual) where T : AuditableEntity
        => _db.Entry(atual).Property<Guid>("EmpresaId").CurrentValue;

    private PessoaPedido Mapear<T>(T atual, Guid lojaId) where T : AuditableEntity
    {
        if (atual is Cliente cliente)
        {
            return new PessoaPedido
            {
                Id = cliente.Id,
                LojaId = lojaId,
                Nome = cliente.Nome,
                Documento = cliente.Documento,
                Telefone = cliente.Telefone,
                TelefoneSecundario = cliente.TelefoneSecundario,
                Foto = cliente.Foto,
                Enderecos = _db.EnderecosCliente.Where(item => item.ClienteId == cliente.Id).Select(MapearEndereco).ToList(),
                UpdatedAt = cliente.UpdatedAt,
                DeletedAt = cliente.DeletedAt
            };
        }

        var vendedor = (Vendedor)(object)atual;
        return new PessoaPedido
        {
            Id = vendedor.Id,
            LojaId = lojaId,
            Nome = vendedor.Nome,
            Documento = vendedor.Documento,
            Telefone = vendedor.Telefone,
            TelefoneSecundario = vendedor.TelefoneSecundario,
            Foto = vendedor.Foto,
            Comissao = vendedor.Comissao,
            UpdatedAt = vendedor.UpdatedAt,
            DeletedAt = vendedor.DeletedAt
        };
    }
}
