using System.Drawing;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.IO;
using AcaiPos.Application.Models;
using AcaiPos.Application.Tickets;

namespace AcaiPos.Desktop.Printing;

/// <summary>
/// Relatório de ajuste de estoque em A4 retrato, no mesmo desenho do movimento de caixa.
/// </summary>
public sealed class AjusteEstoqueA4Printer
{
    public IReadOnlyList<byte[]> RenderPreviewPngs(AjusteEstoqueImpressao impressao)
    {
        using var document = CreateDocument();
        var controller = new PreviewPrintController { UseAntiAlias = true };
        document.PrintController = controller;
        Attach(document, impressao);
        document.Print();

        var pages = new List<byte[]>();
        foreach (PreviewPageInfo info in controller.GetPreviewPageInfo())
        {
            if (info.Image is null)
                continue;
            pages.Add(ToPng(info.Image));
        }

        return pages;
    }

    public bool ShowAndPrint(AjusteEstoqueImpressao impressao)
    {
        using var document = CreateDocument();
        document.PrintController = new StandardPrintController();

        using var dialog = new System.Windows.Forms.PrintDialog
        {
            Document = document,
            AllowSomePages = false,
            AllowSelection = false,
            AllowPrintToFile = false,
            UseEXDialog = true
        };

        var owner = TryOwner();
        var result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (result != System.Windows.Forms.DialogResult.OK)
            return false;

        document.DefaultPageSettings.Landscape = false;
        ApplyA4(document);
        Attach(document, impressao);
        document.Print();
        return true;
    }

    private static PrintDocument CreateDocument()
    {
        var document = new PrintDocument { DocumentName = "Ajuste de estoque" };
        document.DefaultPageSettings.Landscape = false;
        document.DefaultPageSettings.Margins = new Margins(48, 48, 48, 48);
        ApplyA4(document);
        return document;
    }

    private static void Attach(PrintDocument document, AjusteEstoqueImpressao impressao)
    {
        var kit = new DrawKit();
        var cursor = new PageCursor(impressao, kit);
        document.EndPrint += (_, _) => kit.Dispose();
        document.PrintPage += (_, e) => cursor.Draw(e);
    }

    private static byte[] ToPng(Image image)
    {
        var srcWidth = Math.Max(1, image.Width);
        var srcHeight = Math.Max(1, image.Height);
        const int targetWidth = 900;
        var targetHeight = Math.Max(1, (int)Math.Round(targetWidth * (srcHeight / (double)srcWidth)));
        using var bitmap = new Bitmap(targetWidth, targetHeight);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image, 0, 0, targetWidth, targetHeight);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        return stream.ToArray();
    }

    private static void ApplyA4(PrintDocument document)
    {
        PaperSize? a4 = null;
        foreach (PaperSize size in document.PrinterSettings.PaperSizes)
        {
            if (size.Kind == PaperKind.A4)
            {
                a4 = size;
                break;
            }
        }

        document.DefaultPageSettings.PaperSize = a4 ?? new PaperSize("A4", 827, 1169);
    }

    private static System.Windows.Forms.IWin32Window? TryOwner()
    {
        var window = System.Windows.Application.Current?.MainWindow;
        if (window is null)
            return null;

        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        return handle == IntPtr.Zero ? null : new OwnerWindow(handle);
    }

    private sealed class OwnerWindow(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }

    private sealed class PageCursor(AjusteEstoqueImpressao impressao, DrawKit kit)
    {
        private const float RowHeight = 22f;
        private int _item = -1;
        private int _pages;

        public void Draw(PrintPageEventArgs e)
        {
            _pages++;
            var graphics = e.Graphics ?? throw new InvalidOperationException("Impressora sem superfície de desenho.");
            graphics.PageUnit = GraphicsUnit.Point;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            var top = e.MarginBounds.Top * 72f / 100f;
            var left = e.MarginBounds.Left * 72f / 100f;
            var width = e.MarginBounds.Width * 72f / 100f;
            var bottom = (e.MarginBounds.Top + e.MarginBounds.Height) * 72f / 100f;
            var y = top;
            var relatorio = impressao.Relatorio;

            if (_pages > 40)
            {
                e.HasMorePages = false;
                return;
            }

            if (_item < 0)
            {
                y = DrawTitle(graphics, left, y, width);
                y = DrawPair(graphics, left, y, width, "Data", CashMovementTextFormatter.FormatDateTime(relatorio.OcorridoEm));
                y = DrawPair(graphics, left, y, width, "Tipo", AjusteEstoqueTextFormatter.Tipo(relatorio.Tipo));
                y = DrawPair(graphics, left, y, width, "Motivo", relatorio.Motivo);
                if (!string.IsNullOrWhiteSpace(relatorio.Observacao))
                    y = DrawPair(graphics, left, y, width, "Detalhes", relatorio.Observacao.Trim());
                y += 10f;
                _item = 0;
            }

            y = DrawTableHeader(graphics, left, y, width);
            while (_item < relatorio.Itens.Count)
            {
                if (y + RowHeight > bottom)
                {
                    e.HasMorePages = true;
                    return;
                }

                var item = relatorio.Itens[_item];
                var nome = string.IsNullOrWhiteSpace(item.Sku) ? item.Nome : $"{item.Nome}  {item.Sku}";
                DrawRow(graphics, left, y, width, nome, AjusteEstoqueTextFormatter.Quantidade(item.Quantidade), header: false);
                y += RowHeight;
                _item++;
            }

            if (y + 28f > bottom)
            {
                e.HasMorePages = true;
                return;
            }

            graphics.DrawString(
                $"Impresso em {CashMovementTextFormatter.FormatDateTime(impressao.ImpressoEm)}",
                kit.Small,
                kit.Muted,
                new RectangleF(left, y + 8f, width, 16f),
                kit.Center);
            e.HasMorePages = false;
        }

        private float DrawTitle(Graphics graphics, float x, float y, float width)
        {
            graphics.DrawString("Ajuste de estoque", kit.Title, Brushes.Black, new RectangleF(x, y, width, 28f), kit.Left);
            y += 30f;
            var loja = StoreLine();
            if (loja.Length > 0)
            {
                graphics.DrawString(loja, kit.Subtitle, kit.Muted, new RectangleF(x, y, width, 18f), kit.Left);
                y += 20f;
            }

            return y + 6f;
        }

        private float DrawPair(Graphics graphics, float x, float y, float width, string label, string value)
        {
            graphics.DrawString(label, kit.BodyBold, kit.Muted, new RectangleF(x, y, 90f, RowHeight), kit.Left);
            graphics.DrawString(value, kit.Body, Brushes.Black, new RectangleF(x + 96f, y, width - 96f, RowHeight), kit.LeftWrap);
            return y + RowHeight;
        }

        private float DrawTableHeader(Graphics graphics, float x, float y, float width)
        {
            DrawRow(graphics, x, y, width, "Produto", "Quantidade", header: true);
            return y + RowHeight;
        }

        private void DrawRow(Graphics graphics, float x, float y, float width, string label, string value, bool header)
        {
            const float valueWidth = 90f;
            if (header)
                graphics.FillRectangle(kit.HeaderFill, x, y, width, RowHeight);
            var font = header ? kit.SmallBold : kit.Body;
            var brush = header ? kit.Muted : Brushes.Black;
            graphics.DrawString(label, font, brush, new RectangleF(x + 8f, y, width - valueWidth - 12f, RowHeight), kit.Left);
            graphics.DrawString(value, font, brush, new RectangleF(x + width - valueWidth, y, valueWidth - 8f, RowHeight), kit.Right);
            graphics.DrawLine(kit.Line, x, y + RowHeight, x + width, y + RowHeight);
        }

        private string StoreLine()
        {
            var name = impressao.NomeLoja.Trim();
            var code = impressao.CodigoLoja.Trim();
            if (name.Length == 0)
                return code;
            if (code.Length == 0)
                return name;
            return $"{code} · {name}";
        }
    }

    private sealed class DrawKit : IDisposable
    {
        public Font Title { get; } = new("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point);
        public Font Subtitle { get; } = new("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Point);
        public Font Body { get; } = new("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        public Font BodyBold { get; } = new("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        public Font Small { get; } = new("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
        public Font SmallBold { get; } = new("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Point);
        public StringFormat Left { get; } = Create(StringAlignment.Near, StringAlignment.Center, wrap: false);
        public StringFormat LeftWrap { get; } = Create(StringAlignment.Near, StringAlignment.Center, wrap: true);
        public StringFormat Right { get; } = Create(StringAlignment.Far, StringAlignment.Center, wrap: false);
        public StringFormat Center { get; } = Create(StringAlignment.Center, StringAlignment.Center, wrap: false);
        public Brush Muted { get; } = new SolidBrush(Color.FromArgb(90, 98, 110));
        public Brush HeaderFill { get; } = new SolidBrush(Color.FromArgb(245, 243, 240));
        public Pen Line { get; } = new(Color.FromArgb(220, 216, 210));

        public void Dispose()
        {
            Title.Dispose();
            Subtitle.Dispose();
            Body.Dispose();
            BodyBold.Dispose();
            Small.Dispose();
            SmallBold.Dispose();
            Left.Dispose();
            LeftWrap.Dispose();
            Right.Dispose();
            Center.Dispose();
            Muted.Dispose();
            HeaderFill.Dispose();
            Line.Dispose();
        }

        private static StringFormat Create(StringAlignment align, StringAlignment line, bool wrap)
            => new()
            {
                Alignment = align,
                LineAlignment = line,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = wrap ? 0 : StringFormatFlags.NoWrap
            };
    }
}
