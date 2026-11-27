using System.Globalization;
using System.Text;
using AcaiPos.Application.Models;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Tickets;

/// <summary>
/// Relatório de um ajuste manual de estoque em 42 colunas, no estilo do movimento de caixa.
/// </summary>
public sealed class AjusteEstoqueTextFormatter
{
    public const int Width = 42;

    public string Format(AjusteEstoqueImpressao impressao)
    {
        var relatorio = impressao.Relatorio;
        var sb = new StringBuilder();
        sb.AppendLine(Center("AJUSTE DE ESTOQUE"));
        if (!string.IsNullOrWhiteSpace(impressao.NomeLoja))
            sb.AppendLine(Center(impressao.NomeLoja.Trim()));
        if (!string.IsNullOrWhiteSpace(impressao.CodigoLoja))
            sb.AppendLine(Center(impressao.CodigoLoja.Trim()));
        sb.AppendLine(Rule());

        AppendPair(sb, "Data", CashMovementTextFormatter.FormatDateTime(relatorio.OcorridoEm));
        AppendPair(sb, "Tipo", Tipo(relatorio.Tipo));
        AppendPair(sb, "Motivo", relatorio.Motivo);
        if (!string.IsNullOrWhiteSpace(relatorio.Observacao))
            AppendPair(sb, "Detalhes", relatorio.Observacao.Trim().Replace('\n', ' '));
        sb.AppendLine(Rule());

        sb.AppendLine(Center("ITENS"));
        if (relatorio.Itens.Count == 0)
            sb.AppendLine(Clip("Nenhum item nesta operação."));
        else
        {
            foreach (var item in relatorio.Itens)
                AppendItem(sb, item);
        }

        sb.AppendLine(Rule());
        sb.AppendLine(Center($"Impresso em {CashMovementTextFormatter.FormatDateTime(impressao.ImpressoEm)}"));
        sb.AppendLine();
        return sb.ToString();
    }

    public static string Tipo(StockMovementType tipo)
        => tipo == StockMovementType.Exit ? "SAÍDA" : "ENTRADA";

    public static string Quantidade(decimal quantidade)
        => quantidade.ToString("0.###", CultureInfo.CurrentCulture);

    private static void AppendItem(StringBuilder sb, AjusteEstoqueItemRelatorio item)
    {
        var nome = string.IsNullOrWhiteSpace(item.Nome) ? "Produto" : item.Nome.Trim();
        if (!string.IsNullOrWhiteSpace(item.Sku))
            nome = $"{nome} ({item.Sku.Trim()})";
        AppendPair(sb, nome, Quantidade(item.Quantidade));
    }

    private static void AppendPair(StringBuilder sb, string label, string value)
    {
        var safeLabel = string.IsNullOrWhiteSpace(label) ? "—" : label.Trim();
        var safeValue = value ?? string.Empty;
        if (safeLabel.Length + 1 + safeValue.Length <= Width)
        {
            sb.AppendLine(safeLabel + new string(' ', Width - safeLabel.Length - safeValue.Length) + safeValue);
            return;
        }

        foreach (var line in Wrap(safeLabel, Width))
            sb.AppendLine(line);
        sb.AppendLine(Right(safeValue));
    }

    private static List<string> Wrap(string text, int width)
    {
        var result = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var piece = word;
            while (piece.Length > width)
            {
                if (current.Length > 0)
                {
                    result.Add(current);
                    current = string.Empty;
                }

                result.Add(piece[..width]);
                piece = piece[width..];
            }

            if (current.Length == 0)
                current = piece;
            else if (current.Length + 1 + piece.Length <= width)
                current += " " + piece;
            else
            {
                result.Add(current);
                current = piece;
            }
        }

        if (current.Length > 0)
            result.Add(current);
        if (result.Count == 0)
            result.Add(string.Empty);
        return result;
    }

    private static string Center(string text)
    {
        var clipped = Clip(text);
        if (clipped.Length >= Width)
            return clipped;

        var pad = (Width - clipped.Length) / 2;
        return clipped.PadLeft(pad + clipped.Length).PadRight(Width);
    }

    private static string Right(string text)
    {
        var clipped = Clip(text);
        return clipped.Length >= Width ? clipped : clipped.PadLeft(Width);
    }

    private static string Clip(string text)
        => text.Length <= Width ? text : text[..(Width - 1)] + "…";

    private static string Rule() => new('-', Width);
}
