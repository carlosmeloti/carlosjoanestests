using AcaiPos.Api.NFe55;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class MontagemRascunhoNFe55Tests : IDisposable
{
    private readonly string _caminho = Path.Combine(Path.GetTempPath(), $"nfe55-xml-{Guid.NewGuid():N}.db");
    private static readonly DateTimeOffset Emissao = new(2026, 11, 30, 9, 21, 0, TimeSpan.FromHours(-3));

    [Fact]
    public async Task Rascunho_repete_chave_recusa_comando_diferente_e_substitui_antes_da_transmissao()
    {
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db);
        var emissao = await reserva.ReservarAsync(Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, DateTime.UtcNow);
        var comando = Comando("Bolo");

        var primeiro = await montagem.MontarAsync(emissao.Id, comando);
        var repetido = await montagem.MontarAsync(emissao.Id, comando);

        Assert.Equal(primeiro.Chave, repetido.Chave);
        Assert.Equal(primeiro.Cnf, repetido.Cnf);
        Assert.Equal(primeiro.XmlRascunho, repetido.XmlRascunho);
        Assert.Equal(primeiro.DhEmiTexto, ChaveAcessoNFe55.TextoDhEmi(Emissao));
        Assert.Contains("NF-E EMITIDA EM AMBIENTE DE HOMOLOGACAO", primeiro.XmlRascunho, StringComparison.Ordinal);

        await Assert.ThrowsAsync<NFe55Exception>(() => montagem.MontarAsync(emissao.Id, Comando("Torta")));
        var preservado = await db.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissao.Id);
        Assert.Equal(primeiro.XmlRascunho, preservado.XmlRascunho);

        var hashOriginal = primeiro.HashComando;
        var substituido = await montagem.SubstituirAsync(emissao.Id, Comando("Torta"));
        Assert.Equal(primeiro.Chave, substituido.Chave);
        Assert.Equal(primeiro.Cnf, substituido.Cnf);
        Assert.Equal(primeiro.DhEmiTexto, substituido.DhEmiTexto);
        Assert.NotEqual(hashOriginal, substituido.HashComando);

        var outraData = Comando("Torta", Emissao.AddHours(1));
        await Assert.ThrowsAsync<NFe55Exception>(() => montagem.SubstituirAsync(emissao.Id, outraData));

        var tentativa = await db.TentativasEmissaoNFe55.SingleAsync(x => x.EmissaoId == emissao.Id);
        await reserva.AssumirAsync(tentativa.Id, "api", TimeSpan.FromMinutes(2), DateTime.UtcNow);
        await Assert.ThrowsAsync<NFe55Exception>(() => montagem.SubstituirAsync(emissao.Id, Comando("Pudim")));
    }

    [Fact]
    public async Task Falha_antes_da_confirmacao_nao_grava_rascunho()
    {
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db)
        {
            AntesDeConfirmar = _ => throw new InvalidOperationException("falha controlada")
        };
        var emissao = await reserva.ReservarAsync(Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(() => montagem.MontarAsync(emissao.Id, Comando("Bolo")));

        await using var conferido = Criar();
        var gravada = await conferido.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissao.Id);
        Assert.Null(gravada.XmlRascunho);
        Assert.Null(gravada.Chave);
        Assert.Null(gravada.Cnf);
        Assert.Null(gravada.HashComando);
    }

    [Fact]
    public async Task Falha_durante_a_substituicao_preserva_o_rascunho()
    {
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var reserva = new ReservaNumeracaoNFe55(db);
        var montagem = new MontagemRascunhoNFe55(db);
        var emissao = await reserva.ReservarAsync(Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Producao, DateTime.UtcNow);
        var primeiro = await montagem.MontarAsync(emissao.Id, Comando("Bolo"));
        var xml = primeiro.XmlRascunho;
        var hash = primeiro.HashComando;
        var chave = primeiro.Chave;
        var cnf = primeiro.Cnf;
        var dhEmi = primeiro.DhEmiTexto;
        montagem.AntesDeConfirmar = _ => throw new InvalidOperationException("falha controlada");

        await Assert.ThrowsAsync<InvalidOperationException>(() => montagem.SubstituirAsync(emissao.Id, Comando("Torta")));

        await using var conferido = Criar();
        var gravada = await conferido.EmissoesNFe55.AsNoTracking().SingleAsync(x => x.Id == emissao.Id);
        Assert.Equal(xml, gravada.XmlRascunho);
        Assert.Equal(hash, gravada.HashComando);
        Assert.Equal(chave, gravada.Chave);
        Assert.Equal(cnf, gravada.Cnf);
        Assert.Equal(dhEmi, gravada.DhEmiTexto);
    }

    public void Dispose()
    {
        if (File.Exists(_caminho))
            File.Delete(_caminho);
    }

    private CentralDbContext Criar()
    {
        var options = new DbContextOptionsBuilder<CentralDbContext>()
            .UseSqlite($"Data Source={_caminho};Pooling=False")
            .Options;
        return new CentralDbContext(options);
    }

    private static ComandoNFe55 Comando(string descricao, DateTimeOffset? dhEmi = null)
    {
        var item = new ItemComandoNFe55(
            "1",
            descricao,
            "19059090",
            "5102",
            "UN",
            1m,
            10m,
            0m,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Sn102, 0, "102", null, null, null),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            null);
        return new ComandoNFe55(
            dhEmi ?? Emissao,
            "VENDA",
            1,
            1,
            1,
            1,
            AmbienteNFe55.Homologacao,
            new EmitenteComandoNFe55("11222333000181", "Açaí Central", null, "123", 1, new EnderecoNFe55("Rua A", "10", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            new DestinatarioComandoNFe55("12345678901", "Cliente", IndicadorIeNFe55.NaoContribuinte, null, new EnderecoNFe55("Rua B", "20", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            [item],
            [new PagamentoComandoNFe55("01", 10m)]);
    }
}
