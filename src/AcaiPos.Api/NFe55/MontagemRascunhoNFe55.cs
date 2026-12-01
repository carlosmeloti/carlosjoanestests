using System.Data;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.NFe55;

public sealed class MontagemRascunhoNFe55
{
    private readonly CentralDbContext _db;

    public MontagemRascunhoNFe55(CentralDbContext db)
    {
        _db = db;
    }

    public Func<CancellationToken, Task>? AntesDeConfirmar { get; set; }

    public Task<EmissaoNFe55> MontarAsync(
        Guid emissaoId,
        ComandoNFe55 comando,
        CancellationToken cancellationToken = default) =>
        MontarAsync(emissaoId, comando, ContextoMontagemNFe55.Efetivo(), cancellationToken);

    public async Task<EmissaoNFe55> MontarAsync(
        Guid emissaoId,
        ComandoNFe55 comando,
        ContextoMontagemNFe55 contexto,
        CancellationToken cancellationToken = default)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var emissao = await CarregarEmissaoAsync(emissaoId, cancellationToken)
            ?? throw new NFe55Exception("Emissão não encontrada.");
        var hash = comando.Hash(contexto);
        if (emissao.PossuiRascunho)
        {
            emissao.ExigirMesmoComando(hash);
            await transacao.CommitAsync(cancellationToken);
            return emissao;
        }

        var cnf = ChaveAcessoNFe55.GerarCnf(emissao.Numero!.Value);
        var xml = MontadorXmlNFe55.Montar(comando, emissao, cnf, contexto);
        var chave = ChaveAcessoNFe55.Montar(
            comando.Emitente.Endereco.CodigoUf,
            comando.DhEmi,
            emissao.CnpjEmitente,
            emissao.Serie,
            emissao.Numero.Value,
            cnf);
        emissao.GravarRascunho(cnf, chave, ChaveAcessoNFe55.TextoDhEmi(comando.DhEmi), hash, xml);
        await ConfirmarAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return emissao;
    }

    public async Task<EmissaoNFe55> SubstituirAsync(
        Guid emissaoId,
        ComandoNFe55 comando,
        CancellationToken cancellationToken = default)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var emissao = await CarregarEmissaoAsync(emissaoId, cancellationToken)
            ?? throw new NFe55Exception("Emissão não encontrada.");
        var tentativa = await _db.TentativasEmissaoNFe55.SingleAsync(x => x.EmissaoId == emissao.Id, cancellationToken);
        var chave = ChaveAcessoNFe55.Montar(
            comando.Emitente.Endereco.CodigoUf,
            comando.DhEmi,
            emissao.CnpjEmitente,
            emissao.Serie,
            emissao.Numero!.Value,
            emissao.Cnf ?? throw new NFe55Exception("A substituição exige o cNF já gravado."));
        if (!string.Equals(chave, emissao.Chave, StringComparison.Ordinal))
            throw new NFe55Exception("A substituição não pode alterar os componentes da chave.");

        if (tentativa.PossuiAssinatura)
            throw new NFe55Exception("A substituição não é permitida depois da assinatura.");

        var contexto = ContextoMontagemNFe55.Efetivo();
        var xml = MontadorXmlNFe55.Montar(comando, emissao, emissao.Cnf, contexto);
        emissao.SubstituirRascunho(
            ChaveAcessoNFe55.TextoDhEmi(comando.DhEmi),
            comando.Hash(contexto),
            xml,
            tentativa.FoiTransmitida);
        await ConfirmarAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return emissao;
    }

    private async Task ConfirmarAsync(CancellationToken cancellationToken)
    {
        await _db.SaveChangesAsync(cancellationToken);
        if (AntesDeConfirmar is not null)
            await AntesDeConfirmar(cancellationToken);
    }

    private async Task<EmissaoNFe55?> CarregarEmissaoAsync(Guid emissaoId, CancellationToken cancellationToken)
    {
        if (_db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            return await _db.EmissoesNFe55.SingleOrDefaultAsync(x => x.Id == emissaoId, cancellationToken);

        return await _db.EmissoesNFe55
            .FromSqlInterpolated($"SELECT * FROM EmissoesNFe55 WHERE Id = {emissaoId} FOR UPDATE")
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }
}
