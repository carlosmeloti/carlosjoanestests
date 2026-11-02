using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Infrastructure.Sync;

public sealed class SincronizadorPessoas
{
    private readonly CaminhoBancoLocal _caminho;
    private readonly IProtecaoCertificado _protecao;
    private readonly ISyncTransporte _transporte;
    private readonly IAvisoCatalogo _aviso;

    public SincronizadorPessoas(
        CaminhoBancoLocal caminho,
        IProtecaoCertificado protecao,
        ISyncTransporte transporte,
        IAvisoCatalogo aviso)
    {
        _caminho = caminho;
        _protecao = protecao;
        _transporte = transporte;
        _aviso = aviso;
    }

    public async Task SincronizarAsync(CancellationToken cancellationToken = default)
    {
        await using var db = Criar();
        var inscricao = await db.InscricoesTerminais.FirstOrDefaultAsync(cancellationToken);
        if (inscricao is null || !inscricao.Completa)
            return;

        var segredo = _protecao.Revelar(inscricao.SegredoProtegido);
        var houve = await EnviarPendentesAsync(db, inscricao, segredo, cancellationToken);
        houve |= await DescerAsync(db, inscricao, segredo, clientes: true, cancellationToken);
        houve |= await DescerAsync(db, inscricao, segredo, clientes: false, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (houve)
            _aviso.AvisarPessoas();
    }

    private async Task<bool> EnviarPendentesAsync(
        PosDbContext db,
        InscricaoTerminal inscricao,
        string segredo,
        CancellationToken cancellationToken)
    {
        var pendentes = await db.SyncOperations
            .Where(operacao => operacao.Status == SyncStatus.Pending
                && (operacao.AggregateType == SyncAggregateType.Cliente || operacao.AggregateType == SyncAggregateType.Vendedor))
            .OrderBy(operacao => operacao.UpdatedAt)
            .ToListAsync(cancellationToken);

        var houve = false;
        foreach (var operacao in pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pessoa = await MontarAsync(db, operacao, cancellationToken);
            if (pessoa is null)
            {
                operacao.RegistrarRecusa("Pessoa não encontrada.");
                continue;
            }

            var caminho = operacao.AggregateType == SyncAggregateType.Cliente ? "/api/clientes" : "/api/vendedores";
            PessoaRemota? resposta;
            try
            {
                resposta = await _transporte.EnviarPessoaAsync(
                    inscricao.EnderecoApi,
                    inscricao.TerminalId,
                    segredo,
                    caminho,
                    pessoa,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                continue;
            }

            if (resposta is null)
            {
                operacao.RegistrarFalha("Falha ao enviar a pessoa.");
                continue;
            }

            Aplicar(db, operacao.AggregateType, resposta);
            operacao.MarcarSincronizada();
            houve = true;
        }

        return houve;
    }

    private async Task<bool> DescerAsync(
        PosDbContext db,
        InscricaoTerminal inscricao,
        string segredo,
        bool clientes,
        CancellationToken cancellationToken)
    {
        var caminho = clientes ? "/api/clientes" : "/api/vendedores";
        var desde = clientes ? inscricao.ClientesLidoEm : inscricao.VendedoresLidoEm;
        PessoasRecebidas? recebido;
        try
        {
            recebido = await _transporte.ObterPessoasAsync(
                inscricao.EnderecoApi,
                inscricao.TerminalId,
                segredo,
                caminho,
                desde,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }

        if (recebido is null)
            return false;

        var houve = false;
        foreach (var pessoa in recebido.Pessoas)
        {
            if (LocalMaisRecente(db, clientes, pessoa))
                continue;

            Aplicar(db, clientes ? SyncAggregateType.Cliente : SyncAggregateType.Vendedor, pessoa);
            houve = true;
        }

        var agora = DateTime.UtcNow;
        if (clientes)
            inscricao.MarcarClientesLido(agora);
        else
            inscricao.MarcarVendedoresLido(agora);

        return houve;
    }

    private static bool LocalMaisRecente(PosDbContext db, bool clientes, PessoaRemota remota)
    {
        var local = clientes
            ? db.Clientes.FirstOrDefault(item => item.Id == remota.Id)?.UpdatedAt
            : db.Vendedores.FirstOrDefault(item => item.Id == remota.Id)?.UpdatedAt;
        if (local is null || remota.UpdatedAt is null)
            return false;

        var pendente = db.SyncOperations.Any(operacao =>
            operacao.AggregateId == remota.Id
            && operacao.Status == SyncStatus.Pending
            && operacao.AggregateType == (clientes ? SyncAggregateType.Cliente : SyncAggregateType.Vendedor));
        return pendente && local.Value.Ticks > remota.UpdatedAt.Value.Ticks;
    }

    private static async Task<PessoaRemota?> MontarAsync(PosDbContext db, SyncOperation operacao, CancellationToken cancellationToken)
    {
        if (operacao.AggregateType == SyncAggregateType.Cliente)
        {
            var cliente = await db.Clientes.FirstOrDefaultAsync(item => item.Id == operacao.AggregateId, cancellationToken);
            return cliente is null ? null : new PessoaRemota
            {
                Id = cliente.Id,
                Nome = cliente.Nome,
                Documento = cliente.Documento,
                Telefone = cliente.Telefone,
                TelefoneSecundario = cliente.TelefoneSecundario,
                Foto = cliente.Foto,
                UpdatedAt = cliente.UpdatedAt,
                DeletedAt = cliente.DeletedAt
            };
        }

        var vendedor = await db.Vendedores.FirstOrDefaultAsync(item => item.Id == operacao.AggregateId, cancellationToken);
        return vendedor is null ? null : new PessoaRemota
        {
            Id = vendedor.Id,
            Nome = vendedor.Nome,
            Documento = vendedor.Documento,
            Telefone = vendedor.Telefone,
            TelefoneSecundario = vendedor.TelefoneSecundario,
            Foto = vendedor.Foto,
            UpdatedAt = vendedor.UpdatedAt,
            DeletedAt = vendedor.DeletedAt
        };
    }

    private static void Aplicar(PosDbContext db, SyncAggregateType tipo, PessoaRemota remota)
    {
        var quando = remota.UpdatedAt ?? DateTime.UtcNow;
        if (tipo == SyncAggregateType.Cliente)
        {
            var atual = db.Clientes.FirstOrDefault(item => item.Id == remota.Id);
            if (atual is null)
            {
                atual = Cliente.Criar(remota.Nome, remota.Documento, remota.Telefone, remota.TelefoneSecundario, remota.Foto);
                atual.AdotarId(remota.Id);
                db.Add(atual);
            }

            atual.AplicarCentral(remota.Nome, remota.Documento, remota.Telefone, remota.TelefoneSecundario, remota.Foto, quando, remota.DeletedAt);
            return;
        }

        var vendedor = db.Vendedores.FirstOrDefault(item => item.Id == remota.Id);
        if (vendedor is null)
        {
            vendedor = Vendedor.Criar(remota.Nome, remota.Documento, remota.Telefone, remota.TelefoneSecundario, remota.Foto);
            vendedor.AdotarId(remota.Id);
            db.Add(vendedor);
        }

        vendedor.AplicarCentral(remota.Nome, remota.Documento, remota.Telefone, remota.TelefoneSecundario, remota.Foto, quando, remota.DeletedAt);
    }

    private PosDbContext Criar()
    {
        var options = new DbContextOptionsBuilder<PosDbContext>()
            .UseSqlite($"Data Source={_caminho.Caminho}")
            .Options;
        return new PosDbContext(options);
    }
}
