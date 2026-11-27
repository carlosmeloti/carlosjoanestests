using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Color = System.Drawing.Color;
using Font = System.Drawing.Font;
using Image = System.Drawing.Image;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using SizeF = System.Drawing.SizeF;
using System.Globalization;
using AcaiPos.Domain.Etiquetas;
using AcaiPos.Management.Services;

namespace AcaiPos.Management.Printing;

public static class DesenhoEtiqueta
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static byte[] Png(ModeloEtiquetaGestao modelo, ConteudoEtiqueta conteudo)
    {
        const float dpi = CodigoBarrasEtiqueta.DpiCabeca;
        var colunas = Math.Max(1, modelo.Colunas);
        var espacoColunas = modelo.EspacoEntreColunasMm < 0 ? 0 : modelo.EspacoEntreColunasMm;
        var fileira = GradeEtiqueta.LarguraPagina(modelo.LarguraMm, colunas, espacoColunas);
        var papel = GradeEtiqueta.LarguraNoPapel(fileira, modelo.LarguraPapelMm);
        var origemX = GradeEtiqueta.OrigemNoPapel(fileira, modelo.LarguraPapelMm, modelo.PosicaoNoPapel);
        var gap = modelo.EspacoEntreLinhasMm < 0 ? 0 : modelo.EspacoEntreLinhasMm;
        var repeticoes = gap > 0 ? 2 : 1;
        var alturaMm = GradeEtiqueta.AlturaPagina(modelo.AlturaMm, repeticoes, gap);
        var larguraPx = Math.Max(papel, fileira);
        var largura = Math.Max(1, (int)Math.Ceiling(larguraPx / 25.4m * (decimal)dpi));
        var altura = Math.Max(1, (int)Math.Ceiling(alturaMm / 25.4m * (decimal)dpi));
        using var bitmap = new Bitmap(largura, altura);
        bitmap.SetResolution(dpi, dpi);
        using var grafico = Graphics.FromImage(bitmap);
        grafico.Clear(Color.White);
        grafico.PageUnit = GraphicsUnit.Pixel;
        var unidades = dpi / 25.4f;
        using var face = new SolidBrush(Color.FromArgb(0xE8, 0xEA, 0xED));
        for (var linha = 0; linha < repeticoes; linha++)
        {
            var y = linha * (modelo.AlturaMm + gap);
            for (var coluna = 0; coluna < colunas; coluna++)
            {
                var x = origemX + coluna * (modelo.LarguraMm + espacoColunas);
                grafico.FillRectangle(face, (float)x * unidades, (float)y * unidades, modelo.LarguraMm * unidades, modelo.AlturaMm * unidades);
                Desenhar(grafico, x, y, unidades, dpi, modelo, conteudo);
            }
        }
        using var fluxo = new MemoryStream();
        bitmap.Save(fluxo, ImageFormat.Png);
        return fluxo.ToArray();
    }

    public static Bitmap RasterizarFace(ModeloEtiquetaGestao modelo, ConteudoEtiqueta conteudo, float dpi)
    {
        if (dpi < 1)
            dpi = CodigoBarrasEtiqueta.DpiCabeca;
        var largura = Math.Max(1, (int)Math.Ceiling(modelo.LarguraMm / 25.4m * (decimal)dpi));
        var altura = Math.Max(1, (int)Math.Ceiling(modelo.AlturaMm / 25.4m * (decimal)dpi));
        var bitmap = new Bitmap(largura, altura, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        bitmap.SetResolution(dpi, dpi);
        using var grafico = Graphics.FromImage(bitmap);
        grafico.Clear(Color.White);
        grafico.PageUnit = GraphicsUnit.Pixel;
        Desenhar(grafico, 0, 0, dpi / 25.4f, dpi, modelo, conteudo);
        return bitmap;
    }

    public static void Desenhar(
        Graphics grafico,
        decimal origemXmm,
        decimal origemYmm,
        float unidadesPorMm,
        float dpi,
        ModeloEtiquetaGestao modelo,
        ConteudoEtiqueta conteudo)
    {
        grafico.SmoothingMode = SmoothingMode.None;
        grafico.InterpolationMode = InterpolationMode.NearestNeighbor;
        grafico.PixelOffsetMode = PixelOffsetMode.Half;
        grafico.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        foreach (var elemento in modelo.Elementos)
        {
            var caixa = new RectangleF(
                Un(origemXmm + elemento.Xmm, unidadesPorMm),
                Un(origemYmm + elemento.Ymm, unidadesPorMm),
                Un(elemento.LarguraMm, unidadesPorMm),
                Un(elemento.AlturaMm, unidadesPorMm));
            switch (elemento.Propriedade)
            {
                case PropriedadeEtiqueta.Nome:
                    Texto(grafico, conteudo.Nome, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.Preco:
                    Texto(grafico, conteudo.Preco.ToString("C", PtBr), caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.Sku:
                    Texto(grafico, conteudo.Sku, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.EanTexto:
                    Texto(grafico, conteudo.CodigoBarras ?? string.Empty, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.Unidade:
                    Texto(grafico, conteudo.Unidade, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.NomeLoja:
                    Texto(grafico, conteudo.NomeLoja, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.Logo:
                    Logo(grafico, conteudo.Logo, caixa, elemento.Horizontal, elemento.Vertical);
                    break;
                case PropriedadeEtiqueta.CodigoBarras:
                    Barras(grafico, conteudo.CodigoBarras, caixa, unidadesPorMm, dpi, elemento.Horizontal, elemento.Vertical);
                    break;
            }
        }
    }

    private static void Barras(
        Graphics grafico,
        string? codigo,
        RectangleF caixa,
        float unidadesPorMm,
        float dpi,
        AlinhamentoHorizontal horizontal,
        AlinhamentoVertical vertical)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            Texto(grafico, "sem código", caixa, horizontal, vertical);
            return;
        }

        bool[] modulos;
        try
        {
            modulos = CodigoBarrasEtiqueta.Modulos(codigo);
        }
        catch (Exception)
        {
            Texto(grafico, "sem código", caixa, horizontal, vertical);
            return;
        }

        var unidadePorPixel = unidadesPorMm * 25.4f / Math.Max(dpi, 1f);
        var larguraPx = caixa.Width / unidadePorPixel;
        var moduloPx = Math.Max(1, (int)Math.Floor(larguraPx / modulos.Length));
        var modulo = moduloPx * unidadePorPixel;
        var total = modulo * modulos.Length;
        var sobra = Math.Max(0, caixa.Width - total);
        var x = horizontal switch
        {
            AlinhamentoHorizontal.Centro => caixa.X + sobra / 2f,
            AlinhamentoHorizontal.Direita => caixa.X + sobra,
            _ => caixa.X
        };
        using var preto = new SolidBrush(Color.Black);
        foreach (var barra in modulos)
        {
            if (barra)
                grafico.FillRectangle(preto, x, caixa.Y, modulo, caixa.Height);
            x += modulo;
        }
    }

    private static void Logo(Graphics grafico, byte[]? logo, RectangleF caixa, AlinhamentoHorizontal horizontal, AlinhamentoVertical vertical)
    {
        if (logo is null || logo.Length == 0)
            return;

        try
        {
            using var fluxo = new MemoryStream(logo);
            using var imagem = Image.FromStream(fluxo);
            var proporcao = imagem.Width / (float)Math.Max(1, imagem.Height);
            var largura = caixa.Width;
            var altura = largura / proporcao;
            if (altura > caixa.Height)
            {
                altura = caixa.Height;
                largura = altura * proporcao;
            }

            var sobraX = Math.Max(0, caixa.Width - largura);
            var sobraY = Math.Max(0, caixa.Height - altura);
            var x = horizontal switch
            {
                AlinhamentoHorizontal.Centro => caixa.X + sobraX / 2f,
                AlinhamentoHorizontal.Direita => caixa.X + sobraX,
                _ => caixa.X
            };
            var y = vertical switch
            {
                AlinhamentoVertical.Topo => caixa.Y,
                AlinhamentoVertical.Fundo => caixa.Y + sobraY,
                _ => caixa.Y + sobraY / 2f
            };
            grafico.DrawImage(imagem, x, y, largura, altura);
        }
        catch (ArgumentException)
        {
        }
    }

    private static void Texto(
        Graphics grafico,
        string texto,
        RectangleF caixa,
        AlinhamentoHorizontal horizontal,
        AlinhamentoVertical vertical)
    {
        if (string.IsNullOrWhiteSpace(texto) || caixa.Width <= 0 || caixa.Height <= 0)
            return;

        using var formato = new StringFormat
        {
            Alignment = horizontal switch
            {
                AlinhamentoHorizontal.Centro => StringAlignment.Center,
                AlinhamentoHorizontal.Direita => StringAlignment.Far,
                _ => StringAlignment.Near
            },
            LineAlignment = vertical switch
            {
                AlinhamentoVertical.Topo => StringAlignment.Near,
                AlinhamentoVertical.Fundo => StringAlignment.Far,
                _ => StringAlignment.Center
            },
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.LineLimit
        };
        using var familia = new FontFamily("Arial");
        var tamanho = Math.Min(36f, Math.Max(6f, caixa.Height * 72f / grafico.DpiY * 0.72f));
        while (tamanho >= 5f)
        {
            using var fonte = new Font(familia, tamanho, FontStyle.Regular, GraphicsUnit.Point);
            var medida = grafico.MeasureString(texto, fonte, new SizeF(caixa.Width, int.MaxValue), formato);
            if (medida.Width <= caixa.Width + 1f && medida.Height <= caixa.Height + 1f)
            {
                grafico.DrawString(texto, fonte, Brushes.Black, caixa, formato);
                return;
            }

            tamanho -= 0.5f;
        }

        using var minima = new Font(familia, 5f, FontStyle.Regular, GraphicsUnit.Point);
        grafico.DrawString(texto, minima, Brushes.Black, caixa, formato);
    }

    private static float Un(decimal mm, float unidadesPorMm) => (float)mm * unidadesPorMm;
}
