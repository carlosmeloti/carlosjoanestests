using Microsoft.Maui.Controls.Shapes;

namespace AcaiPos.Management.Controls;

public class CaixaMarcacao : ContentView
{
    public static readonly BindableProperty IsCheckedProperty = BindableProperty.Create(
        nameof(IsChecked),
        typeof(bool),
        typeof(CaixaMarcacao),
        false,
        BindingMode.TwoWay);

    private readonly Border _caixa;
    private readonly Label _marca;
    private bool _sobre;

    public CaixaMarcacao()
    {
        _marca = new Label
        {
            Text = "✓",
            FontFamily = "Segoe UI",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            IsVisible = false
        };
        _caixa = new Border
        {
            WidthRequest = 22,
            HeightRequest = 22,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 4 },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = _marca
        };
        Content = _caixa;
        WidthRequest = 28;
        HeightRequest = 28;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;

        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) =>
        {
            if (!IsEnabled)
                return;
            IsChecked = !IsChecked;
        };
        GestureRecognizers.Add(toque);

        var ponteiro = new PointerGestureRecognizer();
        ponteiro.PointerEntered += (_, _) =>
        {
            _sobre = true;
            Pintar();
        };
        ponteiro.PointerExited += (_, _) =>
        {
            _sobre = false;
            Pintar();
        };
        GestureRecognizers.Add(ponteiro);
        Pintar();
    }

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName is nameof(IsChecked) or nameof(IsEnabled))
            Pintar();
    }

    private void Pintar()
    {
        var acento = Cor("Accent", "#D4583B");
        var texto = Cor("TextPrimary", "#F4F1EC");
        var fundo = Cor("BgDeep", "#0F1419");
        var caixa = Cor("BgElevated", "#222C36");
        Opacity = IsEnabled ? 1 : 0.4;
        _marca.IsVisible = IsChecked;
        _marca.TextColor = fundo;
        if (IsChecked)
        {
            _caixa.BackgroundColor = acento;
            _caixa.Stroke = acento;
            return;
        }

        _caixa.BackgroundColor = caixa;
        _caixa.Stroke = _sobre && IsEnabled ? acento : texto;
    }

    private static Color Cor(string chave, string reserva)
    {
        if (Application.Current?.Resources.TryGetValue(chave, out var valor) == true && valor is Color cor)
            return cor;
        return Color.FromArgb(reserva);
    }
}
