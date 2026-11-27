using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Tests;

public class PedidoTests
{
    [Fact]
    public void Pedido_Pago_Nasce_Recebido_Com_Venda()
    {
        var pedido = Pago();

        Assert.Equal(StatusPedido.Recebido, pedido.Status);
        Assert.Equal(SituacaoPagamentoPedido.Pago, pedido.Pagamento);
        Assert.Equal(25m, pedido.Total);
    }

    [Fact]
    public void Pedido_Pago_Exige_Venda()
    {
        Assert.Throws<DomainException>(() => Pedido.Criar(
            Guid.NewGuid(),
            CanalPedido.Loja,
            "1",
            TipoEntregaPedido.Retirada,
            SituacaoPagamentoPedido.Pago,
            [Item()]));
    }

    [Fact]
    public void Entrega_Exige_Endereco_E_Passa_Por_Despacho()
    {
        Assert.Throws<DomainException>(() => Pedido.Criar(
            Guid.NewGuid(),
            CanalPedido.Loja,
            "1",
            TipoEntregaPedido.Entrega,
            SituacaoPagamentoPedido.Pendente,
            [Item()]));

        var pedido = Entrega();
        pedido.Avancar();
        pedido.Avancar();
        pedido.Avancar();
        Assert.Equal(StatusPedido.Pronto, pedido.Status);
        pedido.Avancar();
        Assert.Equal(StatusPedido.SaiuParaEntrega, pedido.Status);
        pedido.Avancar();
        Assert.Equal(StatusPedido.Finalizado, pedido.Status);
    }

    [Fact]
    public void Retirada_Pula_A_Saida_Para_Entrega()
    {
        var pedido = Pago();
        pedido.IrPara(StatusPedido.Pronto);
        Assert.Throws<DomainException>(() => pedido.IrPara(StatusPedido.SaiuParaEntrega));
        pedido.Avancar();

        Assert.Equal(StatusPedido.Finalizado, pedido.Status);
    }

    [Fact]
    public void Status_Anda_Com_Pagamento_Pendente()
    {
        var pedido = Entrega();
        pedido.IrPara(StatusPedido.Finalizado);

        Assert.Equal(StatusPedido.Finalizado, pedido.Status);
        Assert.Equal(SituacaoPagamentoPedido.Pendente, pedido.Pagamento);
    }

    [Fact]
    public void Status_Nao_Volta()
    {
        var pedido = Pago();
        pedido.Avancar();

        Assert.Throws<DomainException>(() => pedido.IrPara(StatusPedido.Recebido));
    }

    [Fact]
    public void Cancelar_Pago_Estorna_E_Finalizado_Recusa()
    {
        var pedido = Pago();
        pedido.Cancelar("cliente desistiu");

        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
        Assert.Equal(SituacaoPagamentoPedido.Estornado, pedido.Pagamento);

        var pronto = Entrega();
        pronto.IrPara(StatusPedido.Finalizado);
        Assert.Throws<DomainException>(() => pronto.Cancelar("tarde"));
    }

    [Fact]
    public void Forma_Nao_Muda_Depois_Do_Pagamento()
    {
        var pedido = Pago();
        Assert.Throws<DomainException>(() => pedido.InformarForma(Guid.NewGuid(), "Dinheiro"));
    }

    [Fact]
    public void Marcar_Pago_Em_Qualquer_Status_Aberto()
    {
        var pedido = Entrega();
        pedido.IrPara(StatusPedido.Finalizado);
        var venda = Guid.NewGuid();
        var caixa = Guid.NewGuid();
        pedido.MarcarPago(venda, "T1", Guid.NewGuid(), "PIX", caixa);

        Assert.Equal(SituacaoPagamentoPedido.Pago, pedido.Pagamento);
        Assert.Equal(StatusPedido.Finalizado, pedido.Status);
        Assert.Equal(venda, pedido.SaleId);
        Assert.Equal(caixa, pedido.CashRegisterId);
    }

    [Fact]
    public void Numero_De_Cinco_Hex_Casa_Pelo_Comeco()
    {
        var id = Guid.Parse("a1b2c3d4-e5f6-7890-abcd-ef1234567890");
        var numero = Pedido.NumeroDe(id);

        Assert.Equal("A1B2C", numero);
        Assert.True(Pedido.ConfereBusca(numero, "a1b2"));
        Assert.True(Pedido.ConfereBusca(numero, "A1B2C"));
        Assert.True(Pedido.ConfereBusca("A1B2C3D4", "A1B2C"));
        Assert.False(Pedido.ConfereBusca(numero, "A1B2C3D4"));
        Assert.False(Pedido.ConfereBusca(numero, "C3D4"));
        Assert.False(Pedido.ConfereBusca(numero, "1"));
    }

    [Fact]
    public void Numero_Curto_Zera_No_Dia_Do_Ciclo_E_A_Busca_Ignora_Zeros()
    {
        var primeiro = Pedido.ProximoNumero([], 1, 1);
        var segundo = Pedido.ProximoNumero([primeiro, "000003C1-2", "P261106"], 1, 1);
        var outroDia = Pedido.ProximoNumero([primeiro], 1, 2);
        var preVenda = Pedido.ProximoNumero(["000004", "000001C1-1"], null, null);

        Assert.Equal("000001C1-1", primeiro);
        Assert.Equal("000002C1-1", segundo);
        Assert.Equal("000001C1-2", outroDia);
        Assert.Equal("000005", preVenda);
        Assert.True(Pedido.ConfereBusca(primeiro, "1C1-1"));
        Assert.True(Pedido.ConfereBusca(primeiro, "000001C1-1"));
        Assert.True(Pedido.ConfereBusca(primeiro, "1C1"));
        Assert.True(Pedido.ConfereBusca(outroDia, "1C1"));
        Assert.False(Pedido.ConfereBusca(outroDia, "1C1-1"));
        Assert.True(Pedido.ConfereBusca(primeiro, "1"));
        Assert.True(Pedido.ConfereBusca("000001C2-1", "000001"));
        Assert.True(Pedido.ConfereBusca("000001", "1"));
        Assert.True(Pedido.ConfereBusca(preVenda, "5"));
        Assert.False(Pedido.ConfereBusca(preVenda, "1"));
        Assert.False(Pedido.ConfereBusca("000010C1-1", "1"));
    }

    [Fact]
    public void Atualizacao_Mais_Nova_Recusa_A_Gravacao()
    {
        var pedido = Pago();
        Assert.Throws<DomainException>(() => pedido.ConferirAtualizacao(pedido.UpdatedAt.AddSeconds(-1)));
        pedido.ConferirAtualizacao(pedido.UpdatedAt);
    }

    private static Pedido Pago()
        => Pedido.Criar(
            Guid.NewGuid(),
            CanalPedido.Loja,
            "T1",
            TipoEntregaPedido.Retirada,
            SituacaoPagamentoPedido.Pago,
            [Item()],
            saleId: Guid.NewGuid(),
            ticket: "T1",
            formaPagamentoDescricao: "PIX");

    private static Pedido Entrega()
        => Pedido.Criar(
            Guid.NewGuid(),
            CanalPedido.PreVenda,
            "P1",
            TipoEntregaPedido.Entrega,
            SituacaoPagamentoPedido.Pendente,
            [Item()],
            endereco: "Rua 1",
            formaPagamentoDescricao: "PIX");

    private static PedidoItem Item()
        => PedidoItem.Criar(Guid.NewGuid(), "Açaí", "ACAI", 1, 25m);
}
