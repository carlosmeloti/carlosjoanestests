using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AcaiPos.Desktop.Controls;

public enum FormatoGrafico
{
    Area,
    Linha,
    Colunas,
    Barras,
    Rosca
}

public sealed class PontoGrafico
{
    public string Rotulo { get; init; } = string.Empty;
    public double Valor { get; init; }
    public string Texto { get; init; } = string.Empty;
    public string Detalhe { get; init; } = string.Empty;
    public int Indice { get; init; }
}

/// <summary>
/// Desenha área, linha, colunas, barras ou rosca com as cores do PDV.
/// </summary>
public sealed class GraficoDesempenho : FrameworkElement
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly Color[] Cores =
    [
        Color.FromRgb(0xD4, 0x58, 0x3B),
        Color.FromRgb(0x2F, 0x9E, 0x7A),
        Color.FromRgb(0xE0, 0xA0, 0x45),
        Color.FromRgb(0x6C, 0x8E, 0xBF),
        Color.FromRgb(0xC4, 0x8B, 0xD0),
        Color.FromRgb(0x7E, 0xC8, 0xC3)
    ];

    private readonly Brush _accent = Congelar(0xFF, 0xD4, 0x58, 0x3B);
    private readonly Brush _accentDim = Congelar(0xB0, 0xD4, 0x58, 0x3B);
    private readonly Brush _muted = Congelar(0xFF, 0x9A, 0xA7, 0xB5);
    private readonly Brush _text = Congelar(0xFF, 0xF4, 0xF1, 0xEC);
    private readonly Brush _grid = Congelar(0xFF, 0x31, 0x40, 0x50);
    private readonly Brush _track = Congelar(0xFF, 0x2A, 0x36, 0x42);
    private readonly Brush _hole = Congelar(0xFF, 0x22, 0x2C, 0x36);
    private readonly Brush _pill = Congelar(0xFF, 0x18, 0x20, 0x28);
    private readonly Pen _gridPen;
    private readonly Pen _linha;
    private readonly LinearGradientBrush _areaFill;
    private int _hover = -1;

    public static readonly DependencyProperty PontosProperty = DependencyProperty.Register(
        nameof(Pontos),
        typeof(System.Collections.IEnumerable),
        typeof(GraficoDesempenho),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnPontosChanged));

    public static readonly DependencyProperty FormatoProperty = DependencyProperty.Register(
        nameof(Formato),
        typeof(FormatoGrafico),
        typeof(GraficoDesempenho),
        new FrameworkPropertyMetadata(FormatoGrafico.Area, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EixoMoedaProperty = DependencyProperty.Register(
        nameof(EixoMoeda),
        typeof(bool),
        typeof(GraficoDesempenho),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public GraficoDesempenho()
    {
        SnapsToDevicePixels = true;
        _gridPen = new Pen(_grid, 1);
        _gridPen.Freeze();
        _linha = new Pen(_accent, 2);
        _linha.Freeze();
        _areaFill = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x99, 0xD4, 0x58, 0x3B), 0),
                new GradientStop(Color.FromArgb(0x00, 0xD4, 0x58, 0x3B), 1)
            }
        };
        _areaFill.Freeze();
    }

    public System.Collections.IEnumerable? Pontos
    {
        get => (System.Collections.IEnumerable?)GetValue(PontosProperty);
        set => SetValue(PontosProperty, value);
    }

    public FormatoGrafico Formato
    {
        get => (FormatoGrafico)GetValue(FormatoProperty);
        set => SetValue(FormatoProperty, value);
    }

    public bool EixoMoeda
    {
        get => (bool)GetValue(EixoMoedaProperty);
        set => SetValue(EixoMoedaProperty, value);
    }

    public static Color Cor(int indice) => Cores[((indice % Cores.Length) + Cores.Length) % Cores.Length];

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 320 : Math.Max(0, availableSize.Width);
        var height = double.IsInfinity(availableSize.Height) ? 160 : Math.Max(0, availableSize.Height);
        return new Size(width, height);
    }

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Formato == FormatoGrafico.Rosca)
            return;

        var indice = IndiceSob(e.GetPosition(this), LerPontos());
        if (indice == _hover)
            return;

        _hover = indice;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover < 0)
            return;

        _hover = -1;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pontos = LerPontos();
        if (RenderSize.Width < 8 || RenderSize.Height < 8 || pontos.Count == 0)
            return;

        switch (Formato)
        {
            case FormatoGrafico.Colunas:
                DrawSerie(dc, pontos, ModoSerie.Colunas);
                break;
            case FormatoGrafico.Linha:
                DrawSerie(dc, pontos, ModoSerie.Linha);
                break;
            case FormatoGrafico.Barras:
                DrawBarras(dc, pontos);
                break;
            case FormatoGrafico.Rosca:
                DrawRosca(dc, pontos);
                break;
            default:
                DrawSerie(dc, pontos, ModoSerie.Area);
                break;
        }
    }

    private enum ModoSerie
    {
        Area,
        Linha,
        Colunas
    }

    private void DrawSerie(DrawingContext dc, IReadOnlyList<PontoGrafico> pontos, ModoSerie modo)
    {
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var max = Math.Max(pontos.Max(p => p.Valor), 0);
        var topo = max <= 0 ? 1 : max * 1.12;
        var plot = new Rect(8, 8, Math.Max(0, RenderSize.Width - 16), Math.Max(0, RenderSize.Height - 30));
        if (plot.Width < 4 || plot.Height < 4)
            return;

        for (var i = 0; i < 4; i++)
        {
            var y = plot.Top + plot.Height * i / 3d;
            dc.DrawLine(_gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        var maximo = Texto(EixoMoeda ? max.ToString("C0", Cultura) : max.ToString("0.##", Cultura), 11, _muted, FontWeights.Normal, dip);
        dc.DrawText(maximo, new Point(plot.Left, plot.Top));

        var slot = plot.Width / pontos.Count;
        if (modo == ModoSerie.Colunas)
            DrawColunas(dc, pontos, plot, slot, topo);
        else
            DrawArea(dc, pontos, plot, slot, topo, preenchimento: modo == ModoSerie.Area);

        var passo = pontos.Count > 14 ? 3 : 1;
        var proximo = plot.Left;
        for (var i = 0; i < pontos.Count; i++)
        {
            if (i % passo != 0 && i != pontos.Count - 1)
                continue;

            var rotulo = Texto(pontos[i].Rotulo, 11, _muted, FontWeights.Normal, dip);
            var x = plot.Left + slot * i + slot / 2 - rotulo.Width / 2;
            if (x < proximo && i != pontos.Count - 1)
                continue;

            x = Math.Clamp(x, plot.Left, Math.Max(plot.Left, plot.Right - rotulo.Width));
            dc.DrawText(rotulo, new Point(x, plot.Bottom + 4));
            proximo = x + rotulo.Width + 6;
        }

        if (_hover >= 0 && _hover < pontos.Count)
            DrawHover(dc, pontos[_hover], plot.Left + slot * _hover + slot / 2, plot, dip);
    }

    private void DrawArea(DrawingContext dc, IReadOnlyList<PontoGrafico> pontos, Rect plot, double slot, double topo, bool preenchimento)
    {
        if (preenchimento)
        {
            var figura = new StreamGeometry();
            using (var ctx = figura.Open())
            {
                var primeiro = Centro(plot, slot, 0, pontos[0].Valor, topo);
                ctx.BeginFigure(new Point(primeiro.X, plot.Bottom), true, true);
                ctx.LineTo(primeiro, true, true);
                for (var i = 1; i < pontos.Count; i++)
                    ctx.LineTo(Centro(plot, slot, i, pontos[i].Valor, topo), true, true);
                ctx.LineTo(new Point(Centro(plot, slot, pontos.Count - 1, 0, topo).X, plot.Bottom), true, true);
            }

            figura.Freeze();
            dc.DrawGeometry(_areaFill, null, figura);
        }

        var linha = new StreamGeometry();
        using (var ctx = linha.Open())
        {
            ctx.BeginFigure(Centro(plot, slot, 0, pontos[0].Valor, topo), false, false);
            for (var i = 1; i < pontos.Count; i++)
                ctx.LineTo(Centro(plot, slot, i, pontos[i].Valor, topo), true, true);
        }

        linha.Freeze();
        dc.DrawGeometry(null, _linha, linha);

        for (var i = 0; i < pontos.Count; i++)
        {
            if (pontos[i].Valor <= 0)
                continue;

            var centro = Centro(plot, slot, i, pontos[i].Valor, topo);
            dc.DrawEllipse(_accent, null, centro, 4, 4);
            dc.DrawEllipse(_hole, null, centro, 2, 2);
        }
    }

    private void DrawColunas(DrawingContext dc, IReadOnlyList<PontoGrafico> pontos, Rect plot, double slot, double topo)
    {
        var largura = Math.Min(36, Math.Max(3, slot * 0.62));
        for (var i = 0; i < pontos.Count; i++)
        {
            var altura = topo <= 0 ? 0 : plot.Height * (pontos[i].Valor / topo);
            var x = plot.Left + slot * i + (slot - largura) / 2;
            if (altura < 2)
            {
                dc.DrawRectangle(_grid, null, new Rect(x, plot.Bottom - 2, largura, 2));
                continue;
            }

            var raio = Math.Min(6, Math.Min(largura / 2, altura / 2));
            var pincel = i == pontos.Count - 1 || i == _hover ? _accent : _accentDim;
            dc.DrawRoundedRectangle(pincel, null, new Rect(x, plot.Bottom - altura, largura, altura), raio, raio);
        }
    }

    private void DrawBarras(DrawingContext dc, IReadOnlyList<PontoGrafico> pontos)
    {
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var max = Math.Max(pontos.Max(p => p.Valor), 1);
        var altura = RenderSize.Height / pontos.Count;
        const double esquerda = 148;
        const double direita = 118;

        for (var i = 0; i < pontos.Count; i++)
        {
            var y = altura * i;
            if (i == _hover)
                dc.DrawRoundedRectangle(Congelar(0x22, 0xD4, 0x58, 0x3B), null, new Rect(0, y + 2, RenderSize.Width, Math.Max(0, altura - 4)), 8, 8);

            var nome = Texto(pontos[i].Rotulo, 13, _text, FontWeights.SemiBold, dip, esquerda - 8);
            dc.DrawText(nome, new Point(0, y + (altura - nome.Height) / 2));

            var faixa = new Rect(esquerda, y + altura / 2 - 5, Math.Max(0, RenderSize.Width - esquerda - direita), 10);
            if (faixa.Width > 0)
            {
                dc.DrawRoundedRectangle(_track, null, faixa, 5, 5);
                var preenchida = faixa.Width * (pontos[i].Valor / max);
                if (preenchida > 0)
                    dc.DrawRoundedRectangle(Pincel(pontos[i].Indice), null, new Rect(faixa.X, faixa.Y, preenchida, faixa.Height), 5, 5);
            }

            var valor = Texto(pontos[i].Texto, 12, _muted, FontWeights.Normal, dip, direita - 8);
            dc.DrawText(valor, new Point(RenderSize.Width - valor.Width, y + (altura - valor.Height) / 2));
        }
    }

    private void DrawRosca(DrawingContext dc, IReadOnlyList<PontoGrafico> pontos)
    {
        var total = pontos.Sum(p => p.Valor);
        var lado = Math.Min(RenderSize.Width, RenderSize.Height);
        var raio = lado / 2 - 12;
        var centro = new Point(RenderSize.Width / 2, RenderSize.Height / 2);
        if (raio <= 4)
            return;

        if (total <= 0)
        {
            var vazio = new Pen(_grid, 14);
            vazio.Freeze();
            dc.DrawEllipse(null, vazio, centro, raio, raio);
            return;
        }

        var gap = pontos.Count > 1 ? 3.5 : 0;
        var disponivel = 360 - gap * pontos.Count;
        var angulo = 0d;
        foreach (var ponto in pontos)
        {
            var varredura = disponivel * (ponto.Valor / total);
            var caneta = new Pen(Pincel(ponto.Indice), 14)
            {
                StartLineCap = PenLineCap.Flat,
                EndLineCap = PenLineCap.Flat
            };
            caneta.Freeze();
            if (varredura >= 359.5)
                dc.DrawEllipse(null, caneta, centro, raio, raio);
            else if (varredura > 0.4)
                dc.DrawGeometry(null, caneta, Arco(centro, raio, angulo, varredura));

            angulo += varredura + gap;
        }
    }

    private void DrawHover(DrawingContext dc, PontoGrafico ponto, double x, Rect plot, double dip)
    {
        dc.DrawLine(new Pen(Congelar(0x66, 0xD4, 0x58, 0x3B), 1), new Point(x, plot.Top), new Point(x, plot.Bottom));
        var legenda = string.IsNullOrWhiteSpace(ponto.Texto) ? ponto.Rotulo : ponto.Texto;
        var texto = Texto(legenda, 12, _text, FontWeights.SemiBold, dip);
        var largura = texto.Width + 16;
        var altura = texto.Height + 8;
        var esquerda = Math.Clamp(x - largura / 2, 0, Math.Max(0, RenderSize.Width - largura));
        var topo = Math.Max(0, plot.Top);
        dc.DrawRoundedRectangle(_pill, new Pen(_grid, 1), new Rect(esquerda, topo, largura, altura), 8, 8);
        dc.DrawText(texto, new Point(esquerda + 8, topo + 4));
    }

    private int IndiceSob(Point ponto, IReadOnlyList<PontoGrafico> pontos)
    {
        if (pontos.Count == 0)
            return -1;

        if (Formato == FormatoGrafico.Barras)
        {
            var altura = RenderSize.Height / pontos.Count;
            if (altura <= 0)
                return -1;
            var indice = (int)(ponto.Y / altura);
            return indice >= 0 && indice < pontos.Count ? indice : -1;
        }

        var plot = new Rect(8, 8, Math.Max(0, RenderSize.Width - 16), Math.Max(0, RenderSize.Height - 30));
        if (!plot.Contains(ponto))
            return -1;

        var slot = plot.Width / pontos.Count;
        if (slot <= 0)
            return -1;

        var indiceSerie = (int)((ponto.X - plot.Left) / slot);
        return indiceSerie >= 0 && indiceSerie < pontos.Count ? indiceSerie : -1;
    }

    private static Point Centro(Rect plot, double slot, int indice, double valor, double topo)
    {
        var x = plot.Left + slot * indice + slot / 2;
        var y = plot.Bottom - (topo <= 0 ? 0 : plot.Height * (valor / topo));
        return new Point(x, y);
    }

    private static StreamGeometry Arco(Point centro, double raio, double inicio, double varredura)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(NaRosca(centro, raio, inicio), false, false);
        ctx.ArcTo(
            NaRosca(centro, raio, inicio + varredura),
            new Size(raio, raio),
            0,
            varredura > 180,
            SweepDirection.Clockwise,
            true,
            false);
        geo.Freeze();
        return geo;
    }

    private static Point NaRosca(Point centro, double raio, double angulo)
    {
        var rad = (angulo - 90) * Math.PI / 180;
        return new Point(centro.X + raio * Math.Cos(rad), centro.Y + raio * Math.Sin(rad));
    }

    private IReadOnlyList<PontoGrafico> LerPontos()
    {
        if (Pontos is null)
            return [];

        if (Pontos is IReadOnlyList<PontoGrafico> lista)
            return lista;

        return Pontos.OfType<PontoGrafico>().ToList();
    }

    private static Brush Pincel(int indice)
    {
        var cor = Cor(indice);
        return Congelar(cor.A, cor.R, cor.G, cor.B);
    }

    private FormattedText Texto(string valor, double tamanho, Brush pincel, FontWeight peso, double dip, double max = 0)
    {
        var texto = new FormattedText(
            valor,
            Cultura,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, peso, FontStretches.Normal),
            tamanho,
            pincel,
            dip)
        {
            Trimming = TextTrimming.CharacterEllipsis
        };

        if (max > 0)
            texto.MaxTextWidth = max;

        return texto;
    }

    private static void OnPontosChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GraficoDesempenho grafico)
            grafico._hover = -1;
    }

    private static SolidColorBrush Congelar(byte a, byte r, byte g, byte b)
    {
        var pincel = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        pincel.Freeze();
        return pincel;
    }
}
