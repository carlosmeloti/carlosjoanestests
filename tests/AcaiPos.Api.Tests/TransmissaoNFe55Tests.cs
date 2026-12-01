using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AcaiPos.Api.NFe55;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class TransmissaoNFe55Tests : IDisposable
{
    private const string Recibo = "351234567890123";
    private const string Protocolo = "135260000000001";
    private readonly string _caminho = Path.Combine(Path.GetTempPath(), $"nfe55-transmissao-{Guid.NewGuid():N}.db");
    private readonly byte[] _chave = RandomNumberGenerator.GetBytes(32);
    private DateTime _agora = new(2026, 11, 30, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Autorizacao_direta_grava_protocolo_e_nao_reenvia()
    {
        var canal = new CanalFalso
        {
            Autorizacao = Retorno("100", "Autorizado", nProt: Protocolo, xmlProc: "<nfeProc/>")
        };
        var (db, transmissao, emissao) = await PrepararAsync(canal);

        var tentativa = await transmissao.TransmitirAsync(emissao.Id);
        var repetida = await transmissao.TransmitirAsync(emissao.Id);

        Assert.Equal(1, canal.Autorizacoes);
        Assert.Equal(EstadoTentativaNFe55.Autorizada, tentativa.Situacao);
        Assert.Equal("100", tentativa.CStat);
        Assert.Equal(Protocolo, tentativa.NProt);
        Assert.Equal("<nfeProc/>", tentativa.XmlProc);
        Assert.Equal(tentativa.XmlAssinado, repetida.XmlAssinado);
        Assert.Equal(EstadoEmissaoNFe55.Autorizado, (await db.EmissoesNFe55.AsNoTracking().SingleAsync()).Estado);
    }

    [Fact]
    public async Task Rejeicao_e_denegacao_nao_devolvem_o_numero()
    {
        var canal = new CanalFalso
        {
            Autorizacao = Retorno("104", "Lote processado", cStatProtocolo: "225", xMotivoProtocolo: "Falha no schema")
        };
        var (db, transmissao, emissao) = await PrepararAsync(canal);
        var tentativa = await transmissao.TransmitirAsync(emissao.Id);
        Assert.Equal(EstadoTentativaNFe55.Rejeitada, tentativa.Situacao);
        Assert.Equal("225", tentativa.CStat);
        Assert.Equal(EstadoEmissaoNFe55.Rejeitado, (await db.EmissoesNFe55.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(1, await db.EmissoesNFe55.CountAsync());
    }

    [Fact]
    public async Task Denegacao_grava_estado_proprio()
    {
        var canal = new CanalFalso
        {
            Autorizacao = Retorno("104", "Lote processado", cStatProtocolo: "110", xMotivoProtocolo: "Denegada")
        };
        var (db, transmissao, emissao) = await PrepararAsync(canal);

        var denegacao = await transmissao.TransmitirAsync(emissao.Id);

        Assert.Equal(EstadoTentativaNFe55.Denegada, denegacao.Situacao);
        Assert.Equal("110", denegacao.CStat);
        Assert.Equal(EstadoEmissaoNFe55.Denegado, (await db.EmissoesNFe55.AsNoTracking().SingleAsync()).Estado);
    }

    [Fact]
    public async Task Fluxo_assincrono_consulta_recibo_somente_depois_do_intervalo()
    {
        var canal = new CanalFalso();
        canal.Recibos.Enqueue(Retorno("105", "Lote em processamento", nRec: Recibo));
        canal.Recibos.Enqueue(Retorno("104", "Lote processado", cStatProtocolo: "100", xMotivoProtocolo: "Autorizado", nProt: Protocolo, xmlProc: "<nfeProc/>"));
        canal.Autorizacao = Retorno("103", "Lote recebido", nRec: Recibo, tMed: 2);
        var (_, transmissao, emissao) = await PrepararAsync(canal);

        var aguardando = await transmissao.TransmitirAsync(emissao.Id);
        Assert.Equal(EstadoTentativaNFe55.AguardandoConfirmacao, aguardando.Situacao);
        Assert.Equal(Recibo, aguardando.NRec);
        Assert.Equal(0, canal.Chaves);
        await Assert.ThrowsAsync<NFe55Exception>(() => transmissao.ConsultarReciboAsync(emissao.Id));
        Assert.Equal(0, canal.ConsultasRecibo);

        _agora = _agora.AddSeconds(2);
        var processando = await transmissao.ConsultarReciboAsync(emissao.Id);
        Assert.Equal("105", processando.CStat);
        Assert.Equal(Recibo, processando.NRec);
        Assert.Equal(EstadoTentativaNFe55.AguardandoConfirmacao, processando.Situacao);
        await Assert.ThrowsAsync<NFe55Exception>(() => transmissao.ConsultarReciboAsync(emissao.Id));
        Assert.Equal(1, canal.ConsultasRecibo);

        _agora = _agora.AddSeconds(2);
        var autorizada = await transmissao.ConsultarReciboAsync(emissao.Id);
        Assert.Equal(EstadoTentativaNFe55.Autorizada, autorizada.Situacao);
        Assert.Equal("100", autorizada.CStat);
        Assert.Equal(Protocolo, autorizada.NProt);
        Assert.Equal(0, canal.Chaves);
        Assert.Equal(1, canal.Autorizacoes);
    }

    [Fact]
    public async Task Falha_de_recibo_preserva_o_nRec()
    {
        var canal = new CanalFalso
        {
            Autorizacao = Retorno("103", "Lote recebido", nRec: Recibo, tMed: 1),
            FalhaRecibo = new FalhaComunicacaoSefazNFe55("Sem comunicação com a SEFAZ.", new TimeoutException())
        };
        var (_, transmissao, emissao) = await PrepararAsync(canal);
        await transmissao.TransmitirAsync(emissao.Id);
        _agora = _agora.AddSeconds(1);

        await Assert.ThrowsAsync<FalhaComunicacaoSefazNFe55>(() => transmissao.ConsultarReciboAsync(emissao.Id));

        await using var conferido = Criar();
        var tentativa = await conferido.TentativasEmissaoNFe55.AsNoTracking().SingleAsync();
        Assert.Equal(EstadoTentativaNFe55.AguardandoConfirmacao, tentativa.Situacao);
        Assert.Equal(Recibo, tentativa.NRec);
        Assert.Equal(0, canal.Chaves);
    }

    [Fact]
    public async Task Falha_de_comunicacao_fica_desconhecida_e_217_nao_reenvia()
    {
        var canal = new CanalFalso
        {
            FalhaAutorizacao = new FalhaComunicacaoSefazNFe55("Sem comunicação com a SEFAZ.", new HttpRequestException())
        };
        var (_, transmissao, emissao) = await PrepararAsync(canal);

        var desconhecida = await transmissao.TransmitirAsync(emissao.Id);
        Assert.Equal(EstadoTentativaNFe55.Desconhecida, desconhecida.Situacao);
        Assert.Null(desconhecida.NRec);
        Assert.Equal(1, canal.Autorizacoes);

        canal.FalhaAutorizacao = null;
        canal.Chave = Retorno("217", "NF-e não consta na base");
        var consultada = await transmissao.ConsultarChaveAsync(emissao.Id);
        Assert.Equal("217", consultada.CStat);
        Assert.Equal(EstadoTentativaNFe55.Desconhecida, consultada.Situacao);
        await Assert.ThrowsAsync<NFe55Exception>(() => transmissao.TransmitirAsync(emissao.Id));
        Assert.Equal(1, canal.Autorizacoes);
        Assert.Equal(1, canal.Chaves);
    }

    [Fact]
    public async Task Consulta_da_chave_com_protocolo_autoriza()
    {
        var canal = new CanalFalso
        {
            FalhaAutorizacao = new FalhaComunicacaoSefazNFe55("Sem comunicação com a SEFAZ.", new TimeoutException()),
            Chave = Retorno("100", "Autorizado", nProt: Protocolo)
        };
        var (db, transmissao, emissao) = await PrepararAsync(canal);
        await transmissao.TransmitirAsync(emissao.Id);

        var autorizada = await transmissao.ConsultarChaveAsync(emissao.Id);

        Assert.Equal(EstadoTentativaNFe55.Autorizada, autorizada.Situacao);
        Assert.Equal(Protocolo, autorizada.NProt);
        Assert.Equal(EstadoEmissaoNFe55.Autorizado, (await db.EmissoesNFe55.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(1, canal.Autorizacoes);
    }

    [Fact]
    public async Task Producao_nao_chama_o_canal()
    {
        var canal = new CanalFalso();
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var reserva = new ReservaNumeracaoNFe55(db);
        var emissao = await reserva.ReservarAsync(Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, _agora);
        var transmissao = new TransmissaoNFe55(db, new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave)), canal)
        {
            Agora = () => _agora
        };

        var erro = await Assert.ThrowsAsync<NFe55Exception>(() => transmissao.TransmitirAsync(emissao.Id));

        Assert.Contains("homologação", erro.Message, StringComparison.Ordinal);
        Assert.Equal(0, canal.Autorizacoes);
    }

    [Fact]
    public async Task Falha_antes_da_confirmacao_nao_grava_protocolo()
    {
        var canal = new CanalFalso
        {
            Autorizacao = Retorno("100", "Autorizado", nProt: Protocolo)
        };
        var (_, transmissao, emissao) = await PrepararAsync(canal);
        transmissao.AntesDeConfirmar = _ => throw new InvalidOperationException("falha controlada");

        await Assert.ThrowsAsync<InvalidOperationException>(() => transmissao.TransmitirAsync(emissao.Id));

        await using var conferido = Criar();
        var tentativa = await conferido.TentativasEmissaoNFe55.AsNoTracking().SingleAsync();
        Assert.Equal(EstadoTentativaNFe55.EmProcessamento, tentativa.Situacao);
        Assert.Null(tentativa.CStat);
        Assert.Null(tentativa.NProt);
    }

    private async Task<(CentralDbContext Db, TransmissaoNFe55 Transmissao, EmissaoNFe55 Emissao)> PrepararAsync(CanalFalso canal)
    {
        var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var (pfx, senha) = CriarPfx();
        await new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave))
            .InstalarAsync(Empresa, "11222333000181", pfx, senha);
        var reserva = new ReservaNumeracaoNFe55(db);
        var emissao = await reserva.ReservarAsync(Empresa, Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, _agora);
        emissao.GravarRascunho("12345678", Chave, "2026-11-30T09:21:00-03:00", new string('a', 64), "<NFe/>");
        emissao.MarcarAssinada();
        var tentativa = await db.TentativasEmissaoNFe55.SingleAsync(x => x.EmissaoId == emissao.Id);
        tentativa.GravarAssinatura("<NFe><Signature></Signature></NFe>", new string('b', 64));
        await db.SaveChangesAsync();
        var transmissao = new TransmissaoNFe55(
            db,
            new CustodiaCertificadoNFe55(db, AnelChavesCustodiaNFe55.Unica(_chave)),
            canal,
            TimeSpan.FromSeconds(1))
        {
            Agora = () => _agora
        };
        return (db, transmissao, emissao);
    }

    private static readonly Guid Empresa = Guid.NewGuid();
    private const string Chave = "35261111222333000181550010000000011123456784";

    private static RetornoSefazNFe55 Retorno(
        string cStat,
        string motivo,
        string? cStatProtocolo = null,
        string? xMotivoProtocolo = null,
        string? nProt = null,
        string? nRec = null,
        int? tMed = null,
        string? xmlProc = null) =>
        new(cStat, motivo, cStatProtocolo, xMotivoProtocolo, nProt, nRec, tMed, "<ret/>", xmlProc);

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
        using var certificado = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        const string senha = "senha-teste";
        return (certificado.Export(X509ContentType.Pfx, senha), senha);
    }

    public void Dispose() => File.Delete(_caminho);

    private sealed class CanalFalso : ICanalSefazNFe55
    {
        public RetornoSefazNFe55? Autorizacao { get; set; }
        public Exception? FalhaAutorizacao { get; set; }
        public Exception? FalhaRecibo { get; set; }
        public RetornoSefazNFe55? Chave { get; set; }
        public Queue<RetornoSefazNFe55> Recibos { get; } = new();
        public int Autorizacoes { get; private set; }
        public int ConsultasRecibo { get; private set; }
        public int Chaves { get; private set; }

        public RetornoSefazNFe55 Autorizar(string xmlAssinado, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
        {
            Autorizacoes++;
            if (FalhaAutorizacao is not null)
                throw FalhaAutorizacao;
            return Autorizacao ?? throw new InvalidOperationException("Sem retorno de autorização.");
        }

        public RetornoSefazNFe55 ConsultarRecibo(string nRec, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
        {
            ConsultasRecibo++;
            if (FalhaRecibo is not null)
                throw FalhaRecibo;
            return Recibos.Dequeue();
        }

        public RetornoSefazNFe55 ConsultarChave(string chave, X509Certificate2 certificado, int codigoUf, AmbienteNFe55 ambiente)
        {
            Chaves++;
            return Chave ?? throw new InvalidOperationException("Sem retorno de chave.");
        }
    }
}
