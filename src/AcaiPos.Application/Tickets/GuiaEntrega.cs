using System.Text;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Tickets;

public static class GuiaEntrega
{
    public const int Largura = 28;

    public static string Formatar(PedidoRemoto pedido)
    {
        var texto = new StringBuilder();
        texto.AppendLine(Centro("GUIA DE ENTREGA"));
        texto.AppendLine(new string('-', Largura));
        Acrescentar(texto, "Pedido :", string.IsNullOrWhiteSpace(pedido.Numero) ? "—" : pedido.Numero.Trim());
        Acrescentar(texto, "Cliente:", Nome(pedido.ClienteNome));
        Acrescentar(texto, "Forma  :", Forma(pedido.FormaPagamentoDescricao));
        texto.AppendLine(Centro(pedido.Pagamento == SituacaoPagamentoPedido.Pago ? "PAGO" : "PAGAMENTO NA ENTREGA"));
        texto.AppendLine(new string('-', Largura));
        texto.AppendLine(Centro("Endereço de Entrega"));
        foreach (var linha in Quebrar(string.IsNullOrWhiteSpace(pedido.Endereco) ? "Endereço não informado" : pedido.Endereco.Trim()))
            texto.AppendLine(linha);
        texto.AppendLine(new string('-', Largura));
        texto.AppendLine();
        return texto.ToString();
    }

    private static string Nome(string? nome)
        => string.IsNullOrWhiteSpace(nome) ? "Não informado" : nome.Trim();

    private static string Forma(string? forma)
        => string.IsNullOrWhiteSpace(forma) ? "Não informada" : forma.Trim();

    private static void Acrescentar(StringBuilder texto, string rotulo, string valor)
    {
        foreach (var linha in Quebrar($"{rotulo} {valor.Replace('\n', ' ').Replace('\r', ' ')}"))
            texto.AppendLine(linha);
    }

    private static IEnumerable<string> Quebrar(string valor)
    {
        var restante = valor.Trim();
        if (restante.Length == 0)
        {
            yield return string.Empty;
            yield break;
        }

        while (restante.Length > Largura)
        {
            var corte = restante.LastIndexOf(' ', Largura - 1);
            if (corte <= 0)
                corte = Largura;
            yield return restante[..corte].TrimEnd();
            restante = restante[corte..].TrimStart();
        }

        if (restante.Length > 0)
            yield return restante;
    }

    private static string Centro(string valor)
    {
        if (valor.Length >= Largura)
            return valor;

        var margem = (Largura - valor.Length) / 2;
        return valor.PadLeft(margem + valor.Length).PadRight(Largura);
    }
}
