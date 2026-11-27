using AcaiPos.Domain.Cashback;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Tests;

public class CashbackTests
{
    [Fact]
    public void Concessao_respeita_minimo_teto_acrescimo_e_o_proprio_cashback()
    {
        Assert.Equal(0, CashbackCalculo.Concessao(CashbackCalculo.BaseElegivel(50, 0, 0), 10, 80, null));
        Assert.Equal(3, CashbackCalculo.Concessao(CashbackCalculo.BaseElegivel(100, 0, 0), 10, 0, 3));
        Assert.Equal(90, CashbackCalculo.BaseElegivel(100, 0, 10));
        Assert.Equal(80, CashbackCalculo.BaseElegivel(100, 10, 10));
        Assert.Equal(9, CashbackCalculo.Concessao(CashbackCalculo.BaseElegivel(100, 0, 10), 10, 0, null));
    }

    [Fact]
    public void Arredondamento_comercial_e_abaixo_de_um_centavo_nao_gera_credito()
    {
        Assert.Equal(1.01m, CashbackCalculo.Dinheiro(1.005m));
        Assert.Equal(0, CashbackCalculo.Concessao(0.04m, 10, 0, null));
        Assert.Equal(0.01m, CashbackCalculo.Concessao(0.05m, 10, 0, null));
    }

    [Fact]
    public void Maximo_de_resgate_nao_passa_do_saldo_nem_do_percentual()
    {
        Assert.Equal(5, CashbackCalculo.MaximoResgate(20, 10, 0, 50, 0));
        Assert.Equal(8, CashbackCalculo.MaximoResgate(8, 100, 0, 50, 0));
        Assert.Equal(0, CashbackCalculo.MaximoResgate(8, 10, 0, 50, 30));
    }

    [Fact]
    public void Consumo_segue_o_vencimento_e_regra_nova_nao_reescreve_o_credito()
    {
        var agora = DateTime.UtcNow;
        var vence = agora.AddDays(10);
        var antigo = Credito(4, 8, vence, agora.AddMinutes(-2));
        var novo = Credito(6, 8, agora.AddDays(40), agora.AddMinutes(-1));
        var ordem = new[] { novo, antigo }.OrderBy(item => item.VenceEm).ThenBy(item => item.CriadoEm).ToList();

        Assert.Equal(4, ordem[0].Tomar(4));
        Assert.Equal(0, ordem[0].SaldoLivre);
        Assert.Equal(6, ordem[1].SaldoLivre);

        var regraNova = CashbackRegra.Criar(Guid.NewGuid(), "Nova", 15, 0, null, 0, 30, 100, 0, agora);
        Assert.Equal(8, antigo.Percentual);
        Assert.Equal(vence, antigo.VenceEm);
        Assert.Equal(15, regraNova.Percentual);
    }

    [Fact]
    public void Gasto_que_nao_volta_vira_devedor_e_a_concessao_seguinte_compensa()
    {
        var carteira = CashbackCarteira.Abrir(Guid.NewGuid(), Guid.NewGuid());
        carteira.CreditarDisponivel(10);
        carteira.ConsumirDisponivel(10);
        carteira.LancarDevedor(10);

        Assert.Equal(0, carteira.Disponivel);
        Assert.Equal(10, carteira.Devedor);
        Assert.Equal(4, carteira.Compensar(4));
        Assert.Equal(6, carteira.Devedor);
        Assert.Equal(0, carteira.Disponivel);
    }

    [Fact]
    public void Restauracao_devolve_ao_livre_ou_expira_na_hora()
    {
        var credito = Credito(10, 10, DateTime.UtcNow.AddDays(1), DateTime.UtcNow);
        credito.Confirmar(credito.Tomar(10));
        credito.RestaurarConsumo(10, expirado: false);
        Assert.Equal(10, credito.SaldoLivre);

        credito.Confirmar(credito.Tomar(10));
        credito.RestaurarConsumo(10, expirado: true);
        Assert.Equal(0, credito.SaldoLivre);
        Assert.Equal(10, credito.Expirado);
    }

    [Fact]
    public void Desconto_abaixo_o_total_e_mantem_o_desconto_comercial()
    {
        var desconto = Venda(100);
        desconto.ApplyDiscount(10);
        desconto.ApplySurcharge(5);
        desconto.DefinirCashback(20, Guid.NewGuid(), TratamentoFiscalCashback.Desconto);

        Assert.Equal(10, desconto.DiscountAmount);
        Assert.Equal(20, desconto.CashbackValor);
        Assert.Equal(75, desconto.Total);

        var pagamento = Venda(100);
        pagamento.ApplyDiscount(10);
        pagamento.DefinirCashback(20, Guid.NewGuid(), TratamentoFiscalCashback.Pagamento);
        pagamento.AddPayment(FormaPagamento.IdCashback, "Cashback", false, 20, externalReference: Guid.NewGuid().ToString());
        pagamento.AddPayment(FormaPagamento.IdPix, "PIX", false, 70);
        pagamento.Complete();

        Assert.Equal(10, pagamento.DiscountAmount);
        Assert.Equal(90, pagamento.Total);
        Assert.Equal(SaleStatus.Completed, pagamento.Status);
    }

    [Fact]
    public void Desconto_integral_conclui_sem_pagamento()
    {
        var venda = Venda(40);
        venda.DefinirCashback(40, Guid.NewGuid(), TratamentoFiscalCashback.Desconto);
        venda.Complete();

        Assert.Equal(0, venda.Total);
        Assert.Equal(SaleStatus.Completed, venda.Status);
    }

    private static Sale Venda(decimal preco)
    {
        var categoria = Category.Create("Bowls");
        var produto = Product.Create("Açaí", "ACAI", [categoria.Id], preco);
        var venda = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "T-CASH");
        venda.AddItem(produto, 1);
        return venda;
    }

    private static CashbackCredito Credito(decimal valor, decimal percentual, DateTime vence, DateTime criado)
    {
        var credito = CashbackCredito.Conceder(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            valor, percentual, 100, criado, vence, aguardandoLiberacao: false);
        typeof(CashbackCredito).GetProperty(nameof(CashbackCredito.CriadoEm))!.SetValue(credito, criado);
        return credito;
    }
}
