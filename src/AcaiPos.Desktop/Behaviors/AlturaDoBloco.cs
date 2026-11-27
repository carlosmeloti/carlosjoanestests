using System.Windows;

namespace AcaiPos.Desktop.Behaviors;

/// <summary>
/// Com um bloco por linha, a altura mínima acompanha a largura.
/// 90% dessa altura cobre a metade da largura, para a foto ao lado não voltar a um quadrado pequeno.
/// </summary>
public static class AlturaDoBloco
{
    public const double Piso = 120;
    public const double Proporcao = 0.56;

    public static readonly DependencyProperty AcompanharLarguraProperty =
        DependencyProperty.RegisterAttached(
            "AcompanharLargura",
            typeof(bool),
            typeof(AlturaDoBloco),
            new PropertyMetadata(false, AoMudar));

    public static void SetAcompanharLargura(DependencyObject element, bool value) =>
        element.SetValue(AcompanharLarguraProperty, value);

    public static bool GetAcompanharLargura(DependencyObject element) =>
        (bool)element.GetValue(AcompanharLarguraProperty);

    private static void AoMudar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement elemento)
            return;

        elemento.SizeChanged -= AoMedir;
        if (e.NewValue is true)
            elemento.SizeChanged += AoMedir;

        Aplicar(elemento);
    }

    private static void AoMedir(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement elemento && e.WidthChanged)
            Aplicar(elemento);
    }

    private static void Aplicar(FrameworkElement elemento)
    {
        var altura = GetAcompanharLargura(elemento) && elemento.ActualWidth > 0
            ? Math.Max(Piso, elemento.ActualWidth * Proporcao)
            : Piso;

        if (Math.Abs(elemento.MinHeight - altura) < 0.5)
            return;

        elemento.MinHeight = altura;
    }
}
