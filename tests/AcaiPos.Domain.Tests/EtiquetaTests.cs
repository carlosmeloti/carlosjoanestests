using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Etiquetas;

namespace AcaiPos.Domain.Tests;

public class EtiquetaTests
{
    [Fact]
    public void Retangulo_Dentro_Da_Face_E_Aceito_E_Fora_E_Recusado()
    {
        var dentro = RetanguloMm.Criar(1, 1, 20, 8, 50, 30);
        Assert.Equal(1m, dentro.X);
        Assert.Equal(20m, dentro.Largura);

        var fora = Assert.Throws<DomainException>(() => RetanguloMm.Criar(40, 1, 20, 8, 50, 30));
        Assert.Equal("A caixa fica fora da etiqueta.", fora.Message);
    }

    [Fact]
    public void Propriedade_Repetida_E_Recusada_E_Midia_Diferente_De_Uma_Tambem()
    {
        var loja = Guid.NewGuid();
        var repetida = Assert.Throws<DomainException>(() => ModeloEtiqueta.Criar(
            loja,
            "Gôndola",
            50,
            30,
            1,
            1,
            0,
            0,
            true,
            [
                new CaixaModelo(PropriedadeEtiqueta.Nome, 1, 1, 40, 6),
                new CaixaModelo(PropriedadeEtiqueta.Nome, 1, 10, 40, 6)
            ]));
        Assert.Equal("A propriedade Nome já está na etiqueta.", repetida.Message);

        var fileiras = Assert.Throws<DomainException>(() => ModeloEtiqueta.Criar(
            loja,
            "Gôndola",
            50,
            30,
            1,
            2,
            0,
            0,
            false,
            [new CaixaModelo(PropriedadeEtiqueta.Nome, 1, 1, 40, 6)]));
        Assert.Equal("A quantidade de fileiras vem da impressão.", fileiras.Message);

        var alinhamento = Assert.Throws<DomainException>(() => ModeloEtiqueta.Criar(
            loja,
            "Gôndola",
            50,
            30,
            1,
            1,
            0,
            0,
            false,
            [new CaixaModelo(PropriedadeEtiqueta.Nome, 1, 1, 40, 6, (AlinhamentoHorizontal)9)]));
        Assert.Equal("Escolha o alinhamento do bloco.", alinhamento.Message);
    }

    [Fact]
    public void Modelo_Novo_Nasce_Com_Nome_Barras_E_Preco_Dentro_Da_Face()
    {
        var modelo = ModeloEtiqueta.Novo(Guid.NewGuid(), "Gôndola", 40, 25, true);

        Assert.Equal(3, modelo.Elementos.Count);
        Assert.Contains(modelo.Elementos, item => item.Propriedade == PropriedadeEtiqueta.Nome);
        Assert.Contains(modelo.Elementos, item => item.Propriedade == PropriedadeEtiqueta.CodigoBarras);
        Assert.Contains(modelo.Elementos, item => item.Propriedade == PropriedadeEtiqueta.Preco && item.Horizontal == AlinhamentoHorizontal.Centro && item.Vertical == AlinhamentoVertical.Meio);
        Assert.Contains(modelo.Elementos, item => item.Propriedade == PropriedadeEtiqueta.Nome && item.Horizontal == AlinhamentoHorizontal.Esquerda);
        foreach (var elemento in modelo.Elementos)
            Assert.True(elemento.Xmm + elemento.LarguraMm <= 40 && elemento.Ymm + elemento.AlturaMm <= 25);
    }

    [Fact]
    public void Pagina_De_Uma_Coluna_Tem_A_Largura_Da_Face()
    {
        Assert.Equal(50m, GradeEtiqueta.LarguraPagina(50, 1, 0));
        var celulas = GradeEtiqueta.Encaixar(2, 50, 30, 1, 1, 0, 0);
        Assert.Equal(0m, celulas[0].OrigemXmm);
        Assert.Equal(1, celulas[1].Pagina);

        Assert.Equal(15m, GradeEtiqueta.OrigemNoPapel(50, 80, AlinhamentoHorizontal.Centro));
        Assert.Equal(30m, GradeEtiqueta.OrigemNoPapel(50, 80, AlinhamentoHorizontal.Direita));
        Assert.Equal(0m, GradeEtiqueta.OrigemNoPapel(50, 0, AlinhamentoHorizontal.Centro));
        Assert.Equal(38m, GradeEtiqueta.AvancoMm(30, 8));
        var estreito = Assert.Throws<DomainException>(() => GradeEtiqueta.ExigirPapel(50, 40, AlinhamentoHorizontal.Centro));
        Assert.Equal("A largura do papel precisa cobrir a etiqueta.", estreito.Message);
    }

    [Fact]
    public void Tres_Colunas_Calculam_A_Pagina_E_A_Origem_Da_Segunda_Celula()
    {
        Assert.Equal(154m, GradeEtiqueta.LarguraPagina(50, 3, 2));
        var celulas = GradeEtiqueta.Encaixar(10, 50, 30, 3, 1, 2, 0);
        Assert.Equal(10, celulas.Count);
        Assert.Equal(52m, celulas[1].OrigemXmm);
        Assert.Equal(0, celulas[1].Pagina);
        Assert.Equal(1, celulas[1].Coluna);
        Assert.Equal(3, celulas[9].Pagina);
        Assert.Equal(0, celulas[9].Coluna);
        Assert.Equal(4, celulas.Select(item => item.Pagina).Distinct().Count());
        Assert.False(GradeEtiqueta.CabeNoPapel(40, 3, 0, 110));
        Assert.True(GradeEtiqueta.CabeNoPapel(40, 2, 0, 80));
        Assert.True(GradeEtiqueta.CabeNoPapel(40, 3, 0, 0));
    }

    [Fact]
    public void Ean13_Do_Codigo_Conhecido_Tem_O_Padrao_Esperado()
    {
        const string codigo = "7891000315507";
        Assert.True(CodigoBarrasEtiqueta.EhEan13(codigo));
        Assert.False(CodigoBarrasEtiqueta.EhEan13("7891000315508"));
        Assert.True(CodigoBarrasEtiqueta.TabelasConsistentes());

        var modulos = CodigoBarrasEtiqueta.Modulos(codigo);
        Assert.Equal(CodigoBarrasEtiqueta.ModulosEan13, modulos.Length);
        Assert.All(modulos.Take(11), bit => Assert.False(bit));
        const string miolo =
            "10101101110010111001100101001110001101010011101010100001011001101001110100111011100101000100101";
        var gravado = string.Concat(modulos.Skip(11).Take(miolo.Length).Select(bit => bit ? "1" : "0"));
        Assert.Equal(miolo, gravado);
        Assert.All(modulos.TakeLast(7), bit => Assert.False(bit));
    }

    [Fact]
    public void Codigo_Que_Nao_E_Ean13_Vira_Code128()
    {
        var modulos = CodigoBarrasEtiqueta.Modulos("A");
        Assert.Equal(66, modulos.Length);
        Assert.All(modulos.Take(10), bit => Assert.False(bit));
    }
}
