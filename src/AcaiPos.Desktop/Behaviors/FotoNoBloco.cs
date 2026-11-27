using System.Windows;
using System.Windows.Media;

namespace AcaiPos.Desktop.Behaviors;

/// <summary>
/// Desenha a foto dentro da faixa, sem pedir o tamanho do arquivo na medida.
/// Assim a porcentagem é a do bloco, e a imagem cabe centralizada, sem distorcer.
/// </summary>
public class FotoNoBloco : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.Register(
            nameof(Source),
            typeof(ImageSource),
            typeof(FotoNoBloco),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    protected override Size MeasureOverride(Size constraint) => new Size(0, 0);

    protected override void OnRender(DrawingContext dc)
    {
        var source = Source;
        if (source is null || RenderSize.Width <= 0 || RenderSize.Height <= 0 || source.Width <= 0 || source.Height <= 0)
            return;

        var escala = Math.Min(RenderSize.Width / source.Width, RenderSize.Height / source.Height);
        var largura = source.Width * escala;
        var altura = source.Height * escala;
        var x = (RenderSize.Width - largura) / 2;
        var y = (RenderSize.Height - altura) / 2;
        dc.DrawImage(source, new Rect(x, y, largura, altura));
    }
}
