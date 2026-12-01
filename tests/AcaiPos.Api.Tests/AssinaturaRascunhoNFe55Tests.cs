using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AcaiPos.Api.NFe55;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class AssinaturaRascunhoNFe55Tests : IDisposable
{
    private readonly string _caminho = Path.Combine(Path.GetTempPath(), $"nfe55-assinatura-{Guid.NewGuid():N}.db");
    private readonly byte[] _chave = RandomNumberGenerator.GetBytes(32);
    private static readonly DateTimeOffset Emissao = new(2026, 11, 30, 9, 21, 0, TimeSpan.FromHours(-3));

    [Fact]
    public async Task Assina_valida_schema_e_recusa_substituicao()
    {
        var empresa = Guid.NewGuid();
        var (pfx, senha) = CriarPfx();
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var custodia = new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave));
        await custodia.InstalarAsync(empresa, "11222333000181", pfx, senha);
        var gravado = await db.CertificadosNFe55.AsNoTracking().SingleAsync();
        Assert.NotEqual(pfx, gravado.PfxCifrado);
        Assert.DoesNotContain(senha, Encoding.UTF8.GetString(gravado.SenhaCifrada));

        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db);
        var emissao = await reserva.ReservarAsync(empresa, Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, DateTime.UtcNow);
        var montada = await montagem.MontarAsync(emissao.Id, Comando());
        var assinatura = new AssinaturaRascunhoNFe55(db, custodia, DiretorioSchema());

        var tentativa = await assinatura.AssinarAsync(emissao.Id);
        var repetida = await assinatura.AssinarAsync(emissao.Id);

        Assert.Contains("<Signature", tentativa.XmlAssinado, StringComparison.Ordinal);
        Assert.Contains("Id=\"NFe" + montada.Chave, tentativa.XmlAssinado, StringComparison.Ordinal);
        Assert.Equal(tentativa.XmlAssinado, repetida.XmlAssinado);
        AssinadorXmlNFe55.Conferir(tentativa.XmlAssinado!);
        ValidadorSchemaNFe55.Validar(tentativa.XmlAssinado!, DiretorioSchema());
        var alterado = tentativa.XmlAssinado!.Replace("VENDA", "VENDA ", StringComparison.Ordinal);
        Assert.Throws<NFe55Exception>(() => AssinadorXmlNFe55.Conferir(alterado));

        await Assert.ThrowsAsync<NFe55Exception>(() => montagem.SubstituirAsync(emissao.Id, Comando("Torta")));
        await using var conferido = Criar();
        var preservada = await conferido.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.Id == tentativa.Id);
        Assert.Equal(tentativa.XmlAssinado, preservada.XmlAssinado);
        Assert.Equal(EstadoEmissaoNFe55.Assinado, (await conferido.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissao.Id)).Estado);
    }

    [Fact]
    public async Task Falha_antes_da_confirmacao_nao_grava_assinatura()
    {
        var empresa = Guid.NewGuid();
        var (pfx, senha) = CriarPfx();
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var custodia = new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave));
        await custodia.InstalarAsync(empresa, "11222333000181", pfx, senha);
        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db);
        var emissao = await reserva.ReservarAsync(empresa, Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);
        await montagem.MontarAsync(emissao.Id, Comando());
        var assinatura = new AssinaturaRascunhoNFe55(db, custodia, DiretorioSchema())
        {
            AntesDeConfirmar = _ => throw new InvalidOperationException("falha controlada")
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => assinatura.AssinarAsync(emissao.Id));

        await using var conferido = Criar();
        var tentativa = await conferido.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.EmissaoId == emissao.Id);
        Assert.Null(tentativa.XmlAssinado);
        Assert.Null(tentativa.HashXmlAssinado);
        Assert.Equal(EstadoEmissaoNFe55.NumeroReservado, (await conferido.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissao.Id)).Estado);
    }

    [Fact]
    public async Task Chave_errada_nao_abre_o_certificado()
    {
        var empresa = Guid.NewGuid();
        var (pfx, senha) = CriarPfx();
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var custodia = new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave));
        await custodia.InstalarAsync(empresa, "11222333000181", pfx, senha);
        var outra = new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(RandomNumberGenerator.GetBytes(32)));

        await Assert.ThrowsAsync<NFe55Exception>(() => outra.AbrirAsync(empresa, "11222333000181"));
    }

    [Fact]
    public async Task Duas_assinaturas_simultaneas_gravam_um_unico_xml()
    {
        var empresa = Guid.NewGuid();
        var (pfx, senha) = CriarPfx();
        await using var preparo = Criar();
        await preparo.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(preparo);
        var custodia = new CustodiaCertificadoNFe55(preparo, AnelChavesCustodiaNFe55.Unica(_chave));
        await custodia.InstalarAsync(empresa, "11222333000181", pfx, senha);
        var reserva = new ReservaNumeracaoNFe55(preparo);
        var montagem = new MontagemRascunhoNFe55(preparo);
        var emissao = await reserva.ReservarAsync(empresa, Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);
        await montagem.MontarAsync(emissao.Id, Comando());

        var gravou = 0;
        using var primeira = Criar();
        using var segunda = Criar();
        var assinaturaUm = Assinatura(primeira);
        var assinaturaDois = Assinatura(segunda);
        assinaturaUm.DepoisDeGravar = () => Interlocked.Increment(ref gravou);
        assinaturaDois.DepoisDeGravar = () => Interlocked.Increment(ref gravou);

        var resultados = await Task.WhenAll(
            assinaturaUm.AssinarAsync(emissao.Id),
            assinaturaDois.AssinarAsync(emissao.Id));

        Assert.Equal(1, gravou);
        Assert.Equal(resultados[0].XmlAssinado, resultados[1].XmlAssinado);
        await using var conferido = Criar();
        var gravadas = await conferido.TentativasEmissaoNFe55.AsNoTracking().Where(x => x.EmissaoId == emissao.Id).ToListAsync();
        Assert.Single(gravadas);
        Assert.Equal(resultados[0].XmlAssinado, gravadas[0].XmlAssinado);
    }

    [Fact]
    public async Task Reforma_em_vigor_e_assinada_e_validada_no_schema()
    {
        var empresa = Guid.NewGuid();
        var (pfx, senha) = CriarPfx();
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var custodia = new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave));
        await custodia.InstalarAsync(empresa, "11222333000181", pfx, senha);
        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db);
        var emissao = await reserva.ReservarAsync(empresa, Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);
        var contexto = ContextoMontagemNFe55.Efetivo(new PoliticaVigenciaReforma(true, true));
        var montada = await montagem.MontarAsync(emissao.Id, ComandoReforma(), contexto);
        var tentativa = await Assinatura(db).AssinarAsync(emissao.Id);

        Assert.Contains("<IBSCBS>", tentativa.XmlAssinado, StringComparison.Ordinal);
        Assert.Contains("<IBSCBSTot>", tentativa.XmlAssinado, StringComparison.Ordinal);
        Assert.Contains("<IS>", tentativa.XmlAssinado, StringComparison.Ordinal);
        Assert.Contains(montada.Chave!, tentativa.XmlAssinado, StringComparison.Ordinal);
        AssinadorXmlNFe55.Conferir(tentativa.XmlAssinado!);
        ValidadorSchemaNFe55.Validar(tentativa.XmlAssinado!, DiretorioSchema());
        using var certificado = await new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave)).AbrirAsync(empresa, "11222333000181");
        Assert.True(certificado.HasPrivateKey);
    }

    [Fact]
    public void Rotacao_preserva_a_versao_que_cifrou_o_material()
    {
        var versao1 = RandomNumberGenerator.GetBytes(32);
        var versao2 = RandomNumberGenerator.GetBytes(32);
        var anelAntigo = new AnelChavesCustodiaNFe55(1, new Dictionary<byte, byte[]> { [1] = versao1 });
        var cifrado = CifraMaterialNFe55.Cifrar(anelAntigo, "pfx"u8.ToArray());
        Assert.Equal(1, cifrado[0]);

        var anelAtual = new AnelChavesCustodiaNFe55(2, new Dictionary<byte, byte[]> { [1] = versao1, [2] = versao2 });
        Assert.Equal("pfx"u8.ToArray(), CifraMaterialNFe55.Decifrar(anelAtual, cifrado));
        Assert.Equal(2, CifraMaterialNFe55.Cifrar(anelAtual, "novo"u8.ToArray())[0]);

        var semHistorico = new AnelChavesCustodiaNFe55(2, new Dictionary<byte, byte[]> { [2] = versao2 });
        Assert.Throws<NFe55Exception>(() => CifraMaterialNFe55.Decifrar(semHistorico, cifrado));
    }

    public void Dispose()
    {
        if (File.Exists(_caminho))
            File.Delete(_caminho);
    }

    private CentralDbContext Criar()
    {
        var options = new DbContextOptionsBuilder<CentralDbContext>()
            .UseSqlite($"Data Source={_caminho};Pooling=False;Default Timeout=30")
            .Options;
        return new CentralDbContext(options);
    }

    private static (byte[] Pfx, string Senha) CriarPfx()
    {
        using var rsa = RSA.Create(2048);
        var pedido = new CertificateRequest("CN=NFe55 Teste", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        pedido.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, false));
        using var certificado = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        const string senha = "senha-teste";
        return (certificado.Export(X509ContentType.Pfx, senha), senha);
    }

    private AssinaturaRascunhoNFe55 Assinatura(CentralDbContext db) =>
        new(db, new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave)), DiretorioSchema());

    private static ComandoNFe55 ComandoReforma()
    {
        var reforma = new ReformaItemNFe55(
            "000", "000001", 10m, 0.1m, 0.01m, 0.1m, 0.01m, 0.02m, 0.9m, 0.09m, 0.1m, 0.01m, "001", "000002", 10m);
        var item = new ItemComandoNFe55(
            "1", "Bolo", "19059090", "5102", "UN", 1m, 10m, 0m,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Sn102, 0, "102", null, null, null),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            reforma);
        return new ComandoNFe55(
            Emissao, "VENDA", 1, 1, 1, 1, AmbienteNFe55.Producao,
            new EmitenteComandoNFe55("11222333000181", "Acai Central", null, "123456789", 1, new EnderecoNFe55("Rua A", "10", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            new DestinatarioComandoNFe55("12345678901", "Cliente", IndicadorIeNFe55.NaoContribuinte, null, new EnderecoNFe55("Rua B", "20", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            [item],
            [new PagamentoComandoNFe55("01", 10m)]);
    }

    private static ComandoNFe55 Comando(string descricao = "Bolo")
    {
        var item = new ItemComandoNFe55(
            "1", descricao, "19059090", "5102", "UN", 1m, 10m, 0m,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Sn102, 0, "102", null, null, null),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            null);
        return new ComandoNFe55(
            Emissao, "VENDA", 1, 1, 1, 1, AmbienteNFe55.Homologacao,
            new EmitenteComandoNFe55("11222333000181", "Acai Central", null, "123456789", 1, new EnderecoNFe55("Rua A", "10", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            new DestinatarioComandoNFe55("12345678901", "Cliente", IndicadorIeNFe55.NaoContribuinte, null, new EnderecoNFe55("Rua B", "20", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            [item],
            [new PagamentoComandoNFe55("01", 10m)]);
    }

    private static string DiretorioSchema()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidato = Path.Combine(dir.FullName, "docs", "ext", "NFe", "PL_010h_v1.03", "NFe");
            if (File.Exists(Path.Combine(candidato, "nfe_v4.00.xsd")))
                return candidato;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Schema da NF-e 55 não encontrado.");
    }
}
