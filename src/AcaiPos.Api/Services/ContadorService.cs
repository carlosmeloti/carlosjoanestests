using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Seguranca;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Domain.Fiscal;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace AcaiPos.Api.Services;

public sealed class ContadorService
{
    public static readonly TimeSpan Vida = TimeSpan.FromHours(8);
    public static readonly TimeSpan PeriodoMaximo = TimeSpan.FromDays(93);

    private readonly CentralDbContext _db;
    private readonly DesafiosContador _desafios;
    private readonly IConfiguration _configuration;

    public ContadorService(CentralDbContext db, DesafiosContador desafios, IConfiguration configuration)
    {
        _db = db;
        _desafios = desafios;
        _configuration = configuration;
    }

    public async Task DefinirCnpjAsync(Guid lojaId, string cnpj, CancellationToken cancellationToken)
    {
        var digitos = ExigirCnpj(cnpj);
        var loja = await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new RecusaApiException("Loja não encontrada.", StatusCodes.Status404NotFound);
        var ocupado = await _db.Stores.AnyAsync(
            item => item.Id != lojaId && EF.Property<string?>(item, "Cnpj") == digitos,
            cancellationToken);
        if (ocupado)
            throw new RecusaApiException("CNPJ já vinculado a outra loja.", StatusCodes.Status409Conflict);

        _db.Entry(loja).Property<string?>("Cnpj").CurrentValue = digitos;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<DesafioContadorResposta> DesafiarAsync(string cnpj, CancellationToken cancellationToken)
    {
        var digitos = ExigirCnpj(cnpj);
        if (await LojaDoCnpjAsync(digitos, cancellationToken) is null)
            throw new RecusaApiException("Empresa não encontrada nesta API.", StatusCodes.Status404NotFound);

        var nonce = _desafios.Emitir(digitos);
        return new DesafioContadorResposta(nonce, DateTime.UtcNow.AddMinutes(2));
    }

    public async Task<SessaoContadorResposta> EntrarAsync(SessaoContadorPedido pedido, CancellationToken cancellationToken)
    {
        var digitos = ExigirCnpj(pedido.Cnpj);
        var nonce = pedido.Nonce ?? string.Empty;
        if (!_desafios.Consumir(nonce, digitos))
            throw new RecusaApiException("Desafio inválido.", StatusCodes.Status401Unauthorized);

        X509Certificate2 certificado;
        byte[] assinatura;
        try
        {
            certificado = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(pedido.Certificado));
            assinatura = Convert.FromBase64String(pedido.Assinatura);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new RecusaApiException("Certificado inválido.", StatusCodes.Status401Unauthorized);
        }

        using (certificado)
        {
            var agora = DateTime.UtcNow;
            if (certificado.NotBefore.ToUniversalTime() > agora || certificado.NotAfter.ToUniversalTime() < agora)
                throw new RecusaApiException("Certificado fora da validade.", StatusCodes.Status401Unauthorized);

            var doCertificado = CnpjCertificado.DeTexto(certificado.Subject)
                ?? Extensoes(certificado);
            if (doCertificado != digitos)
                throw new RecusaApiException("O CNPJ do certificado não confere.", StatusCodes.Status401Unauthorized);

            using var rsa = certificado.GetRSAPublicKey();
            if (rsa is null
                || !rsa.VerifyData(Encoding.UTF8.GetBytes(nonce), assinatura, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new RecusaApiException("Assinatura do certificado não confere.", StatusCodes.Status401Unauthorized);
        }

        var loja = await LojaDoCnpjAsync(digitos, cancellationToken)
            ?? throw new RecusaApiException("Empresa não encontrada nesta API.", StatusCodes.Status404NotFound);
        return Emitir(loja, digitos);
    }

    public async Task<IReadOnlyList<VendaFiscalResumo>> ListarAsync(
        Guid lojaId,
        DateTime desde,
        DateTime ate,
        CancellationToken cancellationToken)
    {
        ExigirPeriodo(desde, ate);
        var pares = await ParesAsync(lojaId, desde, ate, cancellationToken);
        return pares.Select(par => Resumo(par.Venda, par.Documento)).ToList();
    }

    public async Task<VendaFiscalDetalhe> DetalharAsync(Guid lojaId, Guid vendaId, CancellationToken cancellationToken)
    {
        var par = await ParAsync(lojaId, vendaId, cancellationToken);
        var venda = par.Venda;
        var documento = par.Documento;
        return new VendaFiscalDetalhe(
            venda.Id,
            venda.TicketNumber,
            venda.SoldAt,
            venda.Subtotal,
            venda.DiscountAmount,
            venda.SurchargeAmount,
            venda.Total,
            venda.Status.ToString(),
            documento.Chave,
            documento.Serie,
            documento.Numero,
            documento.Status.ToString(),
            !string.IsNullOrWhiteSpace(documento.XmlEvento),
            venda.Items.Select(item => new ItemFiscal(item.ProductName, item.ProductSku, item.Quantity, item.UnitPrice, item.Subtotal)).ToList(),
            venda.Payments.Select(pagamento => new PagamentoFiscal(pagamento.Descricao, pagamento.Amount)).ToList());
    }

    public async Task<(byte[] Conteudo, string Nome)> XmlAsync(
        Guid lojaId,
        Guid vendaId,
        bool evento,
        CancellationToken cancellationToken)
    {
        var documento = (await ParAsync(lojaId, vendaId, cancellationToken)).Documento;
        var texto = evento ? documento.XmlEvento : documento.Xml;
        if (string.IsNullOrWhiteSpace(texto))
            throw new RecusaApiException("XML não encontrado.", StatusCodes.Status404NotFound);

        var nome = string.IsNullOrWhiteSpace(documento.Chave)
            ? $"{documento.Serie}-{documento.Numero}"
            : documento.Chave;
        if (evento)
            nome += "-evento";
        return (Encoding.UTF8.GetBytes(texto), nome + ".xml");
    }

    public async Task<byte[]> ZipAsync(Guid lojaId, DateTime desde, DateTime ate, CancellationToken cancellationToken)
    {
        ExigirPeriodo(desde, ate);
        var pares = await ParesAsync(lojaId, desde, ate, cancellationToken);
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var par in pares)
            {
                var nome = string.IsNullOrWhiteSpace(par.Documento.Chave)
                    ? $"{par.Documento.Serie}-{par.Documento.Numero}"
                    : par.Documento.Chave;
                Escrever(zip, nome + ".xml", par.Documento.Xml);
                if (!string.IsNullOrWhiteSpace(par.Documento.XmlEvento))
                    Escrever(zip, nome + "-evento.xml", par.Documento.XmlEvento);
            }
        }

        return memoria.ToArray();
    }

    private async Task<IReadOnlyList<(Sale Venda, DocumentoFiscal Documento)>> ParesAsync(
        Guid lojaId,
        DateTime desde,
        DateTime ate,
        CancellationToken cancellationToken)
    {
        var vendas = await _db.Sales
            .AsNoTracking()
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .Where(item => item.StoreId == lojaId && item.DeletedAt == null && item.SoldAt >= desde && item.SoldAt < ate)
            .OrderByDescending(item => item.SoldAt)
            .ToListAsync(cancellationToken);
        if (vendas.Count == 0)
            return [];

        var ids = vendas.Select(item => item.Id).ToArray();
        var documentos = await _db.DocumentosFiscais
            .AsNoTracking()
            .Where(item => item.SaleId != null && ids.Contains(item.SaleId.Value) && item.DeletedAt == null && item.Status != StatusDocumentoFiscal.Rejeitada && item.Xml != null && item.Xml != "")
            .ToListAsync(cancellationToken);
        var porVenda = documentos
            .GroupBy(item => item.SaleId!.Value)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.OrderByDescending(item => item.EmitidoEm).First());
        return vendas.Where(item => porVenda.ContainsKey(item.Id)).Select(item => (item, porVenda[item.Id])).ToList();
    }

    private async Task<(Sale Venda, DocumentoFiscal Documento)> ParAsync(
        Guid lojaId,
        Guid vendaId,
        CancellationToken cancellationToken)
    {
        var venda = await _db.Sales
            .AsNoTracking()
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(item => item.Id == vendaId && item.StoreId == lojaId && item.DeletedAt == null, cancellationToken);
        if (venda is null)
            throw new RecusaApiException("Venda não encontrada.", StatusCodes.Status404NotFound);

        var documento = await _db.DocumentosFiscais
            .AsNoTracking()
            .Where(item => item.SaleId == vendaId && item.DeletedAt == null && item.Status != StatusDocumentoFiscal.Rejeitada && item.Xml != null && item.Xml != "")
            .OrderByDescending(item => item.EmitidoEm)
            .FirstOrDefaultAsync(cancellationToken);
        if (documento is null)
            throw new RecusaApiException("Venda sem NFC-e.", StatusCodes.Status404NotFound);

        return (venda, documento);
    }

    private static VendaFiscalResumo Resumo(Sale venda, DocumentoFiscal documento)
        => new(
            venda.Id,
            venda.TicketNumber,
            venda.SoldAt,
            venda.Total,
            venda.Status.ToString(),
            documento.Chave,
            documento.Serie,
            documento.Numero,
            documento.Status.ToString(),
            !string.IsNullOrWhiteSpace(documento.XmlEvento));

    private static void Escrever(ZipArchive zip, string nome, string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return;

        var entrada = zip.CreateEntry(nome, CompressionLevel.Fastest);
        using var destino = entrada.Open();
        var bytes = Encoding.UTF8.GetBytes(texto);
        destino.Write(bytes, 0, bytes.Length);
    }

    private static void ExigirPeriodo(DateTime desde, DateTime ate)
    {
        if (ate <= desde)
            throw new RecusaApiException("Período inválido.");
        if (ate - desde > PeriodoMaximo)
            throw new RecusaApiException("O período máximo é de 93 dias.");
    }

    private static string ExigirCnpj(string? cnpj)
    {
        var digitos = Cnpj.Normalizar(cnpj);
        if (digitos is null || !Cnpj.Valido(digitos))
            throw new RecusaApiException("CNPJ inválido.");
        return digitos;
    }

    private static string? Extensoes(X509Certificate2 certificado)
    {
        foreach (var extensao in certificado.Extensions)
        {
            var cnpj = CnpjCertificado.DeTexto(extensao.Format(false));
            if (cnpj is not null)
                return cnpj;
        }

        return null;
    }

    private Task<Store?> LojaDoCnpjAsync(string cnpj, CancellationToken cancellationToken)
        => _db.Stores.FirstOrDefaultAsync(item => EF.Property<string?>(item, "Cnpj") == cnpj, cancellationToken);

    private SessaoContadorResposta Emitir(Store loja, string cnpj)
    {
        var chave = _configuration["Sync:ChaveAssinatura"]
            ?? throw new InvalidOperationException("Sync:ChaveAssinatura não configurada.");
        var expira = DateTime.UtcNow.Add(Vida);
        var claims = new List<Claim>
        {
            new("sub", loja.Id.ToString()),
            new("store_id", loja.Id.ToString()),
            new("cnpj", cnpj),
            new(Politicas.ClaimUso, Politicas.UsoContador)
        };
        var token = new JwtSecurityToken(
            issuer: Politicas.Emissor,
            audience: Politicas.AudienciaContador,
            claims: claims,
            expires: expira,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)),
                SecurityAlgorithms.HmacSha256));

        return new SessaoContadorResposta(
            new JwtSecurityTokenHandler().WriteToken(token),
            (int)Vida.TotalSeconds,
            loja.Id,
            cnpj,
            loja.Name);
    }
}
