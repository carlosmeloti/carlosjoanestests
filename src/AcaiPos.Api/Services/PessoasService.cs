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

        var quando = pedido.UpdatedAt ?? DateTime.UtcNow;
        var atual = await conjunto.FirstOrDefaultAsync(item => item.Id == pedido.Id, cancellationToken);
        if (atual is not null && LojaDe(atual) != lojaId)
            throw new RecusaApiException("Pessoa pertence a outra loja.");

        if (atual is not null && atual.UpdatedAt.Ticks >= quando.Ticks)
            return Mapear(atual, lojaId);

        if (atual is null)
        {
            atual = Criar<T>(pedido);
            conjunto.Add(atual);
        }

        Aplicar(atual, pedido, quando);
        _db.Entry(atual).Property("LojaId").CurrentValue = lojaId;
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
        var pessoas = await origem
            .Where(item => EF.Property<Guid>(item, "LojaId") == lojaId)
            .Where(item => desde == null || EF.Property<DateTime>(item, "UpdatedAt") > desde || EF.Property<DateTime?>(item, "DeletedAt") > desde)
            .ToListAsync(cancellationToken);

        return new PessoasRemotas { Pessoas = pessoas.Select(item => Mapear(item, lojaId)).ToList() };
    }

    private static T Criar<T>(PessoaPedido pedido) where T : AuditableEntity
    {
        object criada = typeof(T) == typeof(Cliente)
            ? Cliente.Criar(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto)
            : Vendedor.Criar(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto);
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

        ((Vendedor)(object)atual).AplicarCentral(pedido.Nome, pedido.Documento, pedido.Telefone, pedido.TelefoneSecundario, pedido.Foto, quando, pedido.DeletedAt);
    }

    private Guid LojaDe<T>(T atual) where T : AuditableEntity
        => _db.Entry(atual).Property<Guid>("LojaId").CurrentValue;

    private static PessoaPedido Mapear<T>(T atual, Guid lojaId) where T : AuditableEntity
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
            UpdatedAt = vendedor.UpdatedAt,
            DeletedAt = vendedor.DeletedAt
        };
    }
}
