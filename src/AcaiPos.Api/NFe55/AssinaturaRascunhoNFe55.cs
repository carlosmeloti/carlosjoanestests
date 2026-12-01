using System.Data;
using System.Security.Cryptography;
using System.Text;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.NFe55;

public sealed class AssinaturaRascunhoNFe55
{
    private readonly CentralDbContext _db;
    private readonly CustodiaCertificadoNFe55 _custodia;
    private readonly string _diretorioSchema;

    public AssinaturaRascunhoNFe55(CentralDbContext db, CustodiaCertificadoNFe55 custodia, string diretorioSchema)
    {
        _db = db;
        _custodia = custodia;
        _diretorioSchema = diretorioSchema;
    }

    public Func<CancellationToken, Task>? AntesDeConfirmar { get; set; }

    public Action? DepoisDeGravar { get; set; }

    public async Task<TentativaEmissaoNFe55> AssinarAsync(Guid emissaoId, CancellationToken cancellationToken = default)
    {
        await DefinirEsperaSqliteAsync(cancellationToken);
        var existente = await LerSeAssinadaAsync(emissaoId, cancellationToken);
        if (existente is not null)
        {
            await SincronizarRastreadorAsync(emissaoId, cancellationToken);
            return existente;
        }

        var emissao = await _db.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissaoId, cancellationToken);
        var certificado = await _custodia.AbrirAsync(emissao.EmpresaId, emissao.CnpjEmitente, cancellationToken);
        string assinado;
        try
        {
            assinado = AssinadorXmlNFe55.Assinar(emissao.XmlRascunho!, certificado);
            AssinadorXmlNFe55.Conferir(assinado);
            ValidadorSchemaNFe55.Validar(assinado, _diretorioSchema);
        }
        finally
        {
            certificado.Dispose();
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(assinado))).ToLowerInvariant();
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await ReservarLinhasAsync(emissaoId, cancellationToken);
        var gravada = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE TentativasEmissaoNFe55 SET XmlAssinado = {assinado}, HashXmlAssinado = {hash} WHERE EmissaoId = {emissaoId} AND XmlAssinado IS NULL",
            cancellationToken);
        if (gravada != 1)
        {
            await transacao.RollbackAsync(cancellationToken);
            await SincronizarRastreadorAsync(emissaoId, cancellationToken);
            return await _db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
        }

        var estado = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE EmissoesNFe55 SET Estado = {(int)EstadoEmissaoNFe55.Assinado} WHERE Id = {emissaoId} AND Estado = {(int)EstadoEmissaoNFe55.NumeroReservado}",
            cancellationToken);
        if (estado != 1)
            throw new NFe55Exception("A emissão não estava pronta para receber a assinatura.");

        if (AntesDeConfirmar is not null)
            await AntesDeConfirmar(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        DepoisDeGravar?.Invoke();
        await SincronizarRastreadorAsync(emissaoId, cancellationToken);
        return await _db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
    }

    private async Task<TentativaEmissaoNFe55?> LerSeAssinadaAsync(Guid emissaoId, CancellationToken cancellationToken)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await ReservarLinhasAsync(emissaoId, cancellationToken);
        var tentativa = await _db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissaoId, cancellationToken);
        var emissao = await _db.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissaoId, cancellationToken);
        if (!emissao.PossuiRascunho || emissao.HashComando is null)
            throw new NFe55Exception("A assinatura exige o rascunho já gravado.");
        if (tentativa.FoiTransmitida)
            throw new NFe55Exception("A assinatura não altera uma tentativa já transmitida.");
        await transacao.CommitAsync(cancellationToken);
        return tentativa.PossuiAssinatura ? tentativa : null;
    }

    private async Task ReservarLinhasAsync(Guid emissaoId, CancellationToken cancellationToken)
    {
        var tentativa = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE TentativasEmissaoNFe55 SET Ordem = Ordem WHERE EmissaoId = {emissaoId}",
            cancellationToken);
        if (tentativa != 1)
            throw new NFe55Exception("Tentativa de emissão não encontrada.");

        var emissao = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE EmissoesNFe55 SET Estado = Estado WHERE Id = {emissaoId}",
            cancellationToken);
        if (emissao != 1)
            throw new NFe55Exception("Emissão não encontrada.");
    }

    private async Task SincronizarRastreadorAsync(Guid emissaoId, CancellationToken cancellationToken)
    {
        foreach (var entrada in _db.ChangeTracker.Entries<TentativaEmissaoNFe55>().Where(x => x.Entity.EmissaoId == emissaoId).ToList())
            await entrada.ReloadAsync(cancellationToken);
        foreach (var entrada in _db.ChangeTracker.Entries<EmissaoNFe55>().Where(x => x.Entity.Id == emissaoId).ToList())
            await entrada.ReloadAsync(cancellationToken);
    }

    private async Task DefinirEsperaSqliteAsync(CancellationToken cancellationToken)
    {
        if (_db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            await _db.Database.ExecuteSqlRawAsync("PRAGMA busy_timeout = 30000;", cancellationToken);
    }
}
