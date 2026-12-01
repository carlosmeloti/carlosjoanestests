using AcaiPos.Api.NFe55;
using AcaiPos.Api.Persistence;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class ReservaNumeracaoNFe55Tests : IDisposable
{
    private readonly string _caminho = Path.Combine(Path.GetTempPath(), $"nfe55-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Reservas_seguidas_recebem_numeros_diferentes_e_isolam_empresa()
    {
        await using var db = Criar();
        await db.Database.EnsureCreatedAsync();
        await NFe55Schema.GarantirAsync(db);
        var reserva = new ReservaNumeracaoNFe55(db);
        var agora = DateTime.UtcNow;
        var empresa = Guid.NewGuid();
        var outra = Guid.NewGuid();
        var loja = Guid.NewGuid();

        var primeira = await reserva.ReservarAsync(empresa, loja, "11222333000181", 1, AmbienteNFe55.Homologacao, agora);
        var segunda = await reserva.ReservarAsync(empresa, loja, "11222333000181", 1, AmbienteNFe55.Homologacao, agora);
        var outroCnpj = await reserva.ReservarAsync(empresa, loja, "99888777000166", 1, AmbienteNFe55.Homologacao, agora);
        var producao = await reserva.ReservarAsync(empresa, loja, "11222333000181", 1, AmbienteNFe55.Producao, agora);
        var outraEmpresa = await reserva.ReservarAsync(outra, loja, "11444777000155", 1, AmbienteNFe55.Homologacao, agora);

        Assert.Equal(1, primeira.Numero);
        Assert.Equal(2, segunda.Numero);
        Assert.Equal(1, outroCnpj.Numero);
        Assert.Equal(1, producao.Numero);
        Assert.Equal(1, outraEmpresa.Numero);

        var tentativa = await db.TentativasEmissaoNFe55.SingleAsync(x => x.EmissaoId == primeira.Id);
        await reserva.AssumirAsync(tentativa.Id, "api-1", TimeSpan.FromMinutes(2), agora);
        await reserva.RegistrarAusenciaAsync(tentativa.Id);
        var persistida = await db.TentativasEmissaoNFe55.AsNoTracking().SingleAsync(x => x.Id == tentativa.Id);

        Assert.Equal(EstadoTentativaNFe55.Desconhecida, persistida.Situacao);
        Assert.Equal(1, persistida.Numero);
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
}
