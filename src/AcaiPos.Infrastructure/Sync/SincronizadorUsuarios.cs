using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Entities;
using AcaiPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AcaiPos.Infrastructure.Sync;

public sealed class SincronizadorUsuarios
{
    private readonly CaminhoBancoLocal _caminho;
    private readonly IProtecaoCertificado _protecao;
    private readonly ISyncTransporte _transporte;
    private readonly IAvisoCatalogo _aviso;
    private readonly ILogger<SincronizadorUsuarios> _logger;

    public SincronizadorUsuarios(
        CaminhoBancoLocal caminho,
        IProtecaoCertificado protecao,
        ISyncTransporte transporte,
        IAvisoCatalogo aviso,
        ILogger<SincronizadorUsuarios> logger)
    {
        _caminho = caminho;
        _protecao = protecao;
        _transporte = transporte;
        _aviso = aviso;
        _logger = logger;
    }

    public async Task SincronizarAsync(CancellationToken cancellationToken = default)
    {
        await using var db = Criar();
        var inscricao = await db.InscricoesTerminais.FirstOrDefaultAsync(cancellationToken);
        if (inscricao is null || !inscricao.Completa)
            return;

        var segredo = _protecao.Revelar(inscricao.SegredoProtegido);
        UsuariosRecebidos? recebido;
        try
        {
            recebido = await _transporte.ObterUsuariosAsync(
                inscricao.EnderecoApi,
                inscricao.TerminalId,
                segredo,
                inscricao.UsuariosLidoEm,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return;
        }

        if (recebido is null)
            return;

        var houve = false;
        var falhou = false;
        foreach (var usuario in recebido.Usuarios)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await AplicarAsync(db, usuario, cancellationToken);
                houve = true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                falhou = true;
                _logger.LogWarning(ex, "Usuário {UsuarioId} não desceu.", usuario.Id);
                db.ChangeTracker.Clear();
            }
        }

        if (!falhou)
        {
            inscricao.MarcarUsuariosLido(DateTime.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (houve)
            _aviso.AvisarUsuarios();
    }

    private static async Task AplicarAsync(PosDbContext db, UsuarioRecebido remoto, CancellationToken cancellationToken)
    {
        var username = remoto.Username.Trim().ToLowerInvariant();
        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);
        var antigo = await db.Users.FirstOrDefaultAsync(
            usuario => usuario.Username == username && usuario.Id != remoto.Id,
            cancellationToken);
        if (antigo is not null)
        {
            antigo.DeslocarLogin();
            await db.SaveChangesAsync(cancellationToken);
        }

        var atual = await db.Users.FirstOrDefaultAsync(usuario => usuario.Id == remoto.Id, cancellationToken);
        if (atual is null)
        {
            atual = User.Create(remoto.Nome, username, remoto.PinHash, remoto.Papel);
            atual.AdotarId(remoto.Id);
            db.Add(atual);
        }

        atual.AplicarDescida(
            remoto.Nome,
            username,
            remoto.PinHash,
            remoto.Papel,
            remoto.Permissoes,
            remoto.IsActive,
            remoto.UpdatedAt ?? DateTime.UtcNow,
            remoto.DeletedAt);
        await db.SaveChangesAsync(cancellationToken);

        if (antigo is not null)
        {
            await ReapontarAsync(db, antigo.Id, remoto.Id, cancellationToken);
            db.Remove(antigo);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transacao.CommitAsync(cancellationToken);
    }

    private static async Task ReapontarAsync(PosDbContext db, Guid de, Guid para, CancellationToken cancellationToken)
    {
        await db.Sales.Where(item => item.OperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.OperatorId, para), cancellationToken);
        await db.Sales.Where(item => item.CancelledByOperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.CancelledByOperatorId, (Guid?)para), cancellationToken);
        await db.CashRegisters.Where(item => item.OperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.OperatorId, para), cancellationToken);
        await db.CashRegisters.Where(item => item.ClosedByOperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ClosedByOperatorId, (Guid?)para), cancellationToken);
        await db.CashMovements.Where(item => item.OperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.OperatorId, para), cancellationToken);
        await db.StockMovements.Where(item => item.OperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.OperatorId, (Guid?)para), cancellationToken);
        await db.AuditEntries.Where(item => item.OperatorId == de)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.OperatorId, (Guid?)para), cancellationToken);
    }

    private PosDbContext Criar()
    {
        var options = new DbContextOptionsBuilder<PosDbContext>()
            .UseSqlite($"Data Source={_caminho.Caminho}")
            .Options;
        return new PosDbContext(options);
    }
}
