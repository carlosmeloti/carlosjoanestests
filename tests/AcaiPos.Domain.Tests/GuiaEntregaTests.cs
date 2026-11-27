using AcaiPos.Application.Sync;
using AcaiPos.Application.Tickets;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Tests;

public class GuiaEntregaTests
{
    [Fact]
    public void Pedido_Pago_Mostra_Forma_E_Endereco()
    {
        var texto = GuiaEntrega.Formatar(new PedidoRemoto
        {
            Numero = "A1B2C3D4",
            TipoEntrega = TipoEntregaPedido.Entrega,
            ClienteNome = "Maria Souza",
            FormaPagamentoDescricao = "Dinheiro · PIX",
            Pagamento = SituacaoPagamentoPedido.Pago,
            Endereco = "Rua das Flores, 120 - Centro - Campinas/SP"
        });

        Assert.Contains("GUIA DE ENTREGA", texto);
        Assert.Contains("Pedido : A1B2C3D4", texto);
        Assert.Contains("Cliente: Maria Souza", texto);
        Assert.Contains("Forma  : Dinheiro · PIX", texto);
        Assert.Contains("PAGO", texto);
        Assert.DoesNotContain("PAGAMENTO NA ENTREGA", texto);
        Assert.Contains("Endereço de Entrega", texto);
        Assert.Contains("Rua das Flores, 120", texto);
        Assert.All(texto.Split('\n', StringSplitOptions.RemoveEmptyEntries), linha => Assert.True(linha.TrimEnd().Length <= GuiaEntrega.Largura));
    }

    [Fact]
    public void Sem_Pagamento_Diz_Pago_Na_Entrega()
    {
        var texto = GuiaEntrega.Formatar(new PedidoRemoto
        {
            Numero = "FFEEDDCC",
            ClienteNome = "João",
            Pagamento = SituacaoPagamentoPedido.Pendente,
            Endereco = "Avenida muito comprida do bairro industrial, número 1500, bloco B"
        });

        Assert.Contains("Forma  : Não informada", texto);
        Assert.Contains("PAGAMENTO NA ENTREGA", texto);
        Assert.DoesNotContain(texto.Split('\n'), linha => linha.Trim() == "PAGO");
        Assert.Contains("Endereço de Entrega", texto);
        Assert.Contains("Avenida muito comprida", texto);
        Assert.All(texto.Split('\n', StringSplitOptions.RemoveEmptyEntries), linha => Assert.True(linha.TrimEnd().Length <= GuiaEntrega.Largura));
    }

    [Fact]
    public void Pendente_Com_Forma_Mantem_Pagamento_Na_Entrega()
    {
        var texto = GuiaEntrega.Formatar(new PedidoRemoto
        {
            Numero = "AABBCCDD",
            ClienteNome = "Ana",
            FormaPagamentoDescricao = "Dinheiro",
            Pagamento = SituacaoPagamentoPedido.Pendente,
            Endereco = "Rua Nova, 10"
        });

        Assert.Contains("Forma  : Dinheiro", texto);
        Assert.Contains("PAGAMENTO NA ENTREGA", texto);
        Assert.DoesNotContain(texto.Split('\n'), linha => linha.Trim() == "PAGO");
        Assert.All(texto.Split('\n', StringSplitOptions.RemoveEmptyEntries), linha => Assert.True(linha.TrimEnd().Length <= GuiaEntrega.Largura));
    }
}
