using System.Globalization;
using System.Text;
using AcaiPos.Application.Sync;

namespace AcaiPos.PreVenda;

public static class OrcamentoTexto
{
    public static string Montar(
        Guid id,
        DateTime criadoEm,
        string? cliente,
        string? vendedor,
        string? forma,
        IEnumerable<(string Nome, decimal Quantidade, decimal Preco, decimal Desconto)> itens)
    {
        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        var texto = new StringBuilder();
        texto.AppendLine("ORCAMENTO");
        texto.AppendLine(criadoEm.ToLocalTime().ToString("dd/MM/yyyy HH:mm", cultura));
        texto.AppendLine("No " + id.ToString("N")[..8].ToUpperInvariant());
        texto.AppendLine(string.IsNullOrWhiteSpace(cliente) ? "Cliente: nao informado" : "Cliente: " + cliente);
        texto.AppendLine(string.IsNullOrWhiteSpace(vendedor) ? "Vendedor: nao informado" : "Vendedor: " + vendedor);
        if (!string.IsNullOrWhiteSpace(forma))
            texto.AppendLine("Forma: " + forma);
        texto.AppendLine(new string('-', 42));
        decimal total = 0;
        foreach (var item in itens)
        {
            var bruto = decimal.Round(item.Quantidade * item.Preco, 2);
            var desconto = decimal.Round(item.Desconto, 2);
            if (desconto < 0)
                desconto = 0;
            if (desconto > bruto)
                desconto = bruto;
            var subtotal = bruto - desconto;
            total += subtotal;
            texto.AppendLine($"{item.Quantidade.ToString("0.###", cultura)} x {item.Nome}");
            texto.AppendLine($"  {item.Preco.ToString("C", cultura)}   {subtotal.ToString("C", cultura)}");
            if (desconto > 0)
                texto.AppendLine($"  Desconto {desconto.ToString("C", cultura)}");
        }

        texto.AppendLine(new string('-', 42));
        texto.AppendLine("TOTAL " + total.ToString("C", cultura));
        return texto.ToString();
    }

    public static string Montar(OrcamentoRemoto orcamento)
        => Montar(
            orcamento.Id,
            orcamento.CriadoEm == default ? DateTime.UtcNow : orcamento.CriadoEm,
            orcamento.ClienteNome,
            orcamento.VendedorNome,
            orcamento.FormaPagamentoDescricao,
            orcamento.Itens.Select(item => (item.ProductName, item.Quantity, item.UnitPrice, item.DiscountAmount)));
}
