using System.Data;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.NFe55;

public sealed class ReservaNumeracaoNFe55
{
    private readonly CentralDbContext _db;

    public ReservaNumeracaoNFe55(CentralDbContext db)
    {
        _db = db;
    }

    public async Task<EmissaoNFe55> ReservarAsync(
        Guid empresaId,
        Guid lojaId,
        string cnpjEmitente,
        int serie,
        AmbienteNFe55 ambiente,
        DateTime agoraUtc,
        CancellationToken cancellationToken = default)
    {
        var cnpj = CnpjFiscal.Normalizar(cnpjEmitente);
        var serieValida = SerieNFe55.Validar(serie);
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var sequencia = await CarregarSequenciaAsync(empresaId, cnpj, serieValida, ambiente, cancellationToken);
        if (sequencia is null)
        {
            sequencia = SequenciaNFe55.Criar(empresaId, cnpj, serieValida, ambiente);
            _db.SequenciasNFe55.Add(sequencia);
        }

        var numero = sequencia.Reservar();
        var emissao = EmissaoNFe55.Criar(empresaId, lojaId, cnpj, serieValida, ambiente, agoraUtc);
        emissao.AtribuirNumero(numero);
        var tentativa = TentativaEmissaoNFe55.Abrir(emissao, agoraUtc);
        _db.EmissoesNFe55.Add(emissao);
        _db.TentativasEmissaoNFe55.Add(tentativa);
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return emissao;
    }

    public async Task<TentativaEmissaoNFe55> AssumirAsync(
        Guid tentativaId,
        string posseId,
        TimeSpan prazo,
        DateTime agoraUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var tentativa = await CarregarTentativaAsync(tentativaId, cancellationToken)
            ?? throw new NFe55Exception("Tentativa de emissão não encontrada.");
        tentativa.Assumir(posseId, agoraUtc, prazo);
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return tentativa;
    }

    public async Task<TentativaEmissaoNFe55> RegistrarAusenciaAsync(
        Guid tentativaId,
        CancellationToken cancellationToken = default)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var tentativa = await CarregarTentativaAsync(tentativaId, cancellationToken)
            ?? throw new NFe55Exception("Tentativa de emissão não encontrada.");
        tentativa.RegistrarAusenciaDeResposta();
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return tentativa;
    }

    private async Task<SequenciaNFe55?> CarregarSequenciaAsync(
        Guid empresaId,
        string cnpj,
        int serie,
        AmbienteNFe55 ambiente,
        CancellationToken cancellationToken)
    {
        if (Sqlite())
        {
            return await _db.SequenciasNFe55.SingleOrDefaultAsync(
                x => x.EmpresaId == empresaId && x.CnpjEmitente == cnpj && x.Serie == serie && x.Ambiente == ambiente,
                cancellationToken);
        }

        return await _db.SequenciasNFe55
            .FromSqlInterpolated($"""
                SELECT * FROM SequenciasNFe55
                WHERE EmpresaId = {empresaId} AND CnpjEmitente = {cnpj} AND Serie = {serie} AND Ambiente = {(int)ambiente}
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task<TentativaEmissaoNFe55?> CarregarTentativaAsync(Guid tentativaId, CancellationToken cancellationToken)
    {
        if (Sqlite())
            return await _db.TentativasEmissaoNFe55.SingleOrDefaultAsync(x => x.Id == tentativaId, cancellationToken);

        return await _db.TentativasEmissaoNFe55
            .FromSqlInterpolated($"""
                SELECT * FROM TentativasEmissaoNFe55
                WHERE Id = {tentativaId}
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    private bool Sqlite() =>
        _db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
}
