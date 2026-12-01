using AcaiPos.NFe55;

namespace AcaiPos.Domain.Tests;

public class ComandoNFe55HashTests
{
    private static readonly DateTimeOffset Emissao = new(2026, 11, 30, 9, 21, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Identificacao_muda_quando_o_xml_mudaria()
    {
        var baseHash = Comando().Hash(ContextoMontagemNFe55.Efetivo());
        var alteracoes = new[]
        {
            Comando(descricao: "Torta"),
            Comando(unidade: "KG"),
            Comando(origem: 1),
            Comando(baseIcms: 2m),
            Comando(aliquotaPis: 0.65m),
            Comando(logradouro: "Rua B"),
            Comando(fantasia: "Outra"),
            Comando(ieDestinatario: "123456789"),
            Comando(dhEmi: Emissao.ToUniversalTime()),
            Comando(pagamento: 9m),
            Comando(valorIbs: 0.10m)
        };

        Assert.All(alteracoes, comando => Assert.NotEqual(baseHash, comando.Hash(ContextoMontagemNFe55.Efetivo())));
    }

    [Fact]
    public void Identificacao_muda_com_vigencia_e_versao_do_contexto()
    {
        var comando = Comando();
        var atual = comando.Hash(ContextoMontagemNFe55.Efetivo());
        var vigencia = comando.Hash(ContextoMontagemNFe55.Efetivo(new PoliticaVigenciaReforma(true, false)));
        var versao = comando.Hash(ContextoMontagemNFe55.Efetivo() with { VersaoSchema = "4.01" });

        Assert.NotEqual(atual, vigencia);
        Assert.NotEqual(atual, versao);
    }

    [Fact]
    public void Unitarios_que_arredondam_igual_conservam_a_identificacao()
    {
        var primeiro = Comando(unitario: 1.00000000001m).Hash(ContextoMontagemNFe55.Efetivo());
        var segundo = Comando(unitario: 1.00000000004m).Hash(ContextoMontagemNFe55.Efetivo());

        Assert.Equal(primeiro, segundo);
    }

    private static ComandoNFe55 Comando(
        string descricao = "Bolo",
        string unidade = "UN",
        int origem = 0,
        decimal? baseIcms = null,
        decimal aliquotaPis = 0m,
        string logradouro = "Rua A",
        string? fantasia = null,
        string? ieDestinatario = null,
        DateTimeOffset? dhEmi = null,
        decimal pagamento = 10m,
        decimal? valorIbs = null,
        decimal unitario = 10m)
    {
        var reforma = valorIbs is null
            ? null
            : new ReformaItemNFe55("000", "000001", 10m, 0.1m, valorIbs, 0m, 0m, valorIbs, 0m, 0m, null, null);
        var item = new ItemComandoNFe55(
            "1",
            descricao,
            "19059090",
            "5102",
            unidade,
            1m,
            unitario,
            0m,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Cst00, origem, "00", baseIcms, baseIcms is null ? null : 18m, baseIcms is null ? null : 1.80m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Aliquota, "01", 10m, aliquotaPis, 0m),
            new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, "49", 0m, 0m, 0m),
            reforma);
        return new ComandoNFe55(
            dhEmi ?? Emissao,
            "VENDA",
            1,
            1,
            1,
            1,
            AmbienteNFe55.Producao,
            new EmitenteComandoNFe55("11222333000181", "Açaí Central", fantasia, "123456789", 3, new EnderecoNFe55(logradouro, "10", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            new DestinatarioComandoNFe55("12345678901", "Cliente", IndicadorIeNFe55.NaoContribuinte, ieDestinatario, new EnderecoNFe55("Rua B", "20", "Centro", "Sao Paulo", "SP", 35, "3550308", "01001000")),
            [item],
            [new PagamentoComandoNFe55("01", pagamento)]);
    }
}
