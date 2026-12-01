using System.Security.Cryptography.X509Certificates;
using System.Text;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.NFe55;

public sealed class CustodiaCertificadoNFe55
{
    private readonly CentralDbContext _db;
    private readonly AnelChavesCustodiaNFe55 _chaves;

    public CustodiaCertificadoNFe55(CentralDbContext db, AnelChavesCustodiaNFe55 chaves)
    {
        _db = db;
        _chaves = chaves;
    }

    public async Task<CertificadoNFe55> InstalarAsync(
        Guid empresaId,
        string cnpj,
        byte[] pfx,
        string senha,
        CancellationToken cancellationToken = default)
    {
        var documento = CnpjFiscal.Normalizar(cnpj);
        var existente = await _db.CertificadosNFe55.AnyAsync(
            x => x.EmpresaId == empresaId && x.Cnpj == documento && x.Ativo,
            cancellationToken);
        if (existente)
            throw new NFe55Exception("Já existe certificado ativo para este CNPJ.");

        using var certificado = AbrirPfx(pfx, senha);
        var gravado = CertificadoNFe55.Instalar(
            empresaId,
            documento,
            CifraMaterialNFe55.Cifrar(_chaves, pfx),
            CifraMaterialNFe55.Cifrar(_chaves, Encoding.UTF8.GetBytes(senha)),
            certificado.NotBefore.ToUniversalTime(),
            certificado.NotAfter.ToUniversalTime());
        _db.CertificadosNFe55.Add(gravado);
        await _db.SaveChangesAsync(cancellationToken);
        return gravado;
    }

    public async Task<X509Certificate2> AbrirAsync(Guid empresaId, string cnpj, CancellationToken cancellationToken = default)
    {
        var documento = CnpjFiscal.Normalizar(cnpj);
        var gravado = await _db.CertificadosNFe55.SingleOrDefaultAsync(
            x => x.EmpresaId == empresaId && x.Cnpj == documento && x.Ativo,
            cancellationToken) ?? throw new NFe55Exception("Certificado do emitente não encontrado.");
        var pfx = CifraMaterialNFe55.Decifrar(_chaves, gravado.PfxCifrado);
        var senha = Encoding.UTF8.GetString(CifraMaterialNFe55.Decifrar(_chaves, gravado.SenhaCifrada));
        return AbrirPfx(pfx, senha);
    }

    private static X509Certificate2 AbrirPfx(byte[] pfx, string senha)
    {
        try
        {
            return X509CertificateLoader.LoadPkcs12(pfx, senha, X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (Exception ex) when (ex is not NFe55Exception)
        {
            throw new NFe55Exception("Não foi possível abrir o certificado.");
        }
    }
}
