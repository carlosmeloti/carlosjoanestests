using AcaiPos.NFe55;

namespace AcaiPos.Domain.Tests;

public class ChaveAcessoNFe55Tests
{
    [Theory]
    [InlineData("3526111122233300018155001000000001112345678", 4)]
    [InlineData("352611AB12CD34EF560155001000000042198765432", 1)]
    [InlineData("3326011122233300018155889123456789110203040", 7)]
    public void Dv_confere_com_constante_e_com_algoritmo_independente(string corpo, int esperado)
    {
        Assert.Equal(esperado, ChaveAcessoNFe55.CalcularDv(corpo));
        Assert.Equal(esperado, DvReferencia(corpo));
    }

    [Fact]
    public void Chave_numerica_e_alfanumerica_usam_o_mesmo_tamanho()
    {
        var emissao = new DateTimeOffset(2026, 11, 30, 9, 21, 0, TimeSpan.FromHours(-3));
        var numerica = ChaveAcessoNFe55.Montar(35, emissao, "11222333000181", 1, 1, "12345678");
        var alfanumerica = ChaveAcessoNFe55.Montar(35, emissao, "ab12cd34ef5601", 12, 42, "98765432");

        Assert.Equal(44, numerica.Length);
        Assert.Equal(44, alfanumerica.Length);
        Assert.EndsWith("4", numerica);
        Assert.Contains("AB12CD34EF5601", alfanumerica, StringComparison.Ordinal);
        Assert.Equal(44, alfanumerica.Count(char.IsAscii));
    }

    [Theory]
    [InlineData("00000000")]
    [InlineData("11111111")]
    [InlineData("00000042")]
    public void Cnf_rejeita_zeros_digitos_iguais_e_o_numero_completado(string cnf)
    {
        Assert.False(ChaveAcessoNFe55.Aceito(cnf, 42));
        Assert.Throws<NFe55Exception>(() => ChaveAcessoNFe55.Corpo(35, new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), "11222333000181", 1, 42, cnf));
    }

    [Fact]
    public void Cnf_aceita_codigo_distinto_e_geracao_criptografica_varia()
    {
        Assert.True(ChaveAcessoNFe55.Aceito("12345678", 42));

        var gerados = Enumerable.Range(0, 32).Select(_ => ChaveAcessoNFe55.GerarCnf(42)).ToList();

        Assert.All(gerados, cnf =>
        {
            Assert.Equal(8, cnf.Length);
            Assert.True(ChaveAcessoNFe55.Aceito(cnf, 42));
            Assert.DoesNotContain(cnf, new[] { "00000000", "11111111", "00000042" });
        });
        Assert.True(gerados.Distinct().Count() > 1);
    }

    [Fact]
    public void Cnpj_alfanumerico_permanece_texto_na_chave()
    {
        var corpo = ChaveAcessoNFe55.Corpo(35, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), "AB12CD34EF5601", 1, 42, "98765432");

        Assert.Contains("AB12CD34EF5601", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain(".", corpo);
    }

    private static int DvReferencia(string corpo)
    {
        var pesos = new int[43];
        var peso = 2;
        for (var i = 42; i >= 0; i--)
        {
            pesos[i] = peso;
            peso = peso == 9 ? 2 : peso + 1;
        }

        long soma = 0;
        for (var i = 0; i < corpo.Length; i++)
            soma += (corpo[i] - 48L) * pesos[i];

        var resto = (int)(soma % 11);
        return resto < 2 ? 0 : 11 - resto;
    }
}
