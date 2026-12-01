using AcaiPos.NFe55;

namespace AcaiPos.Domain.Tests;

public class NFe55NucleoTests
{
    [Fact]
    public void Cnpj_alfanumerico_e_preservado_como_texto()
    {
        Assert.Equal("AB12CD34EF5601", CnpjFiscal.Normalizar(" ab12cd34ef5601 "));
    }

    [Fact]
    public void Serie_fora_da_faixa_do_aplicativo_e_recusada()
    {
        Assert.Throws<NFe55Exception>(() => SerieNFe55.Validar(890));
    }

    [Fact]
    public void Sequencias_de_ambientes_diferentes_nao_compartilham_numero()
    {
        var empresa = Guid.NewGuid();
        var producao = SequenciaNFe55.Criar(empresa, "11222333000181", 1, AmbienteNFe55.Producao);
        var homologacao = SequenciaNFe55.Criar(empresa, "11222333000181", 1, AmbienteNFe55.Homologacao);

        Assert.Equal(1, producao.Reservar());
        Assert.Equal(2, producao.Reservar());
        Assert.Equal(1, homologacao.Reservar());
    }

    [Fact]
    public void Numero_reservado_nao_volta_para_a_sequencia()
    {
        var emissao = EmissaoNFe55.Criar(
            Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, DateTime.UtcNow);
        emissao.AtribuirNumero(7);

        Assert.Throws<NFe55Exception>(() => emissao.AtribuirNumero(8));
        Assert.Equal(7, emissao.Numero);
    }

    [Fact]
    public void Posse_expirada_pode_ser_reassumida_sem_novo_numero()
    {
        var agora = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var emissao = EmissaoNFe55.Criar(
            Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, agora);
        emissao.AtribuirNumero(4);
        var tentativa = TentativaEmissaoNFe55.Abrir(emissao, agora);
        tentativa.Assumir("instancia-a", agora, TimeSpan.FromMinutes(2));

        Assert.False(tentativa.PodeTransmitir("instancia-b", agora.AddMinutes(1)));
        tentativa.Assumir("instancia-b", agora.AddMinutes(3), TimeSpan.FromMinutes(2));

        Assert.True(tentativa.PodeTransmitir("instancia-b", agora.AddMinutes(4)));
        Assert.Equal(4, tentativa.Numero);
    }

    [Fact]
    public void Resultado_desconhecido_bloqueia_retransmissao_cega()
    {
        var agora = DateTime.UtcNow;
        var emissao = EmissaoNFe55.Criar(
            Guid.NewGuid(), Guid.NewGuid(), "11222333000181", 1, AmbienteNFe55.Homologacao, agora);
        emissao.AtribuirNumero(9);
        var tentativa = TentativaEmissaoNFe55.Abrir(emissao, agora);
        tentativa.Assumir("instancia-a", agora, TimeSpan.FromMinutes(2));
        tentativa.RegistrarAusenciaDeResposta();

        Assert.False(tentativa.PodeTransmitir("instancia-a", agora.AddSeconds(1)));
        Assert.Throws<NFe55Exception>(() => tentativa.Assumir("instancia-a", agora.AddMinutes(5), TimeSpan.FromMinutes(1)));
    }
}
