using System.Collections.ObjectModel;
using System.Collections.Specialized;
using AcaiPos.Domain.Etiquetas;
using AcaiPos.Management.ViewModels;
using Microsoft.Maui.Layouts;

namespace AcaiPos.Management.Controls;

public class EditorEtiqueta : ContentView
{
    public const double LarguraTela = 420;
    private const double Alca = 14;

    public static readonly BindableProperty CaixasProperty = BindableProperty.Create(
        nameof(Caixas),
        typeof(ObservableCollection<CaixaEditor>),
        typeof(EditorEtiqueta),
        propertyChanged: (bindable, antigo, novo) =>
            ((EditorEtiqueta)bindable).TrocarCaixas(
                antigo as ObservableCollection<CaixaEditor>,
                novo as ObservableCollection<CaixaEditor>));

    public static readonly BindableProperty LarguraMmProperty = BindableProperty.Create(
        nameof(LarguraMm),
        typeof(int),
        typeof(EditorEtiqueta),
        50,
        propertyChanged: (bindable, _, _) => ((EditorEtiqueta)bindable).Redesenhar());

    public static readonly BindableProperty AlturaMmProperty = BindableProperty.Create(
        nameof(AlturaMm),
        typeof(int),
        typeof(EditorEtiqueta),
        30,
        propertyChanged: (bindable, _, _) => ((EditorEtiqueta)bindable).Redesenhar());

    private readonly AbsoluteLayout _area = new()
    {
        BackgroundColor = Colors.White,
        WidthRequest = LarguraTela,
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Start
    };

    private readonly Dictionary<CaixaEditor, VisualElement> _visuais = [];
    private ObservableCollection<CaixaEditor>? _caixas;
    private CaixaEditor? _ativo;
    private CaixaEditor? _escolhida;
    private bool _pressionado;
    private bool _redimensionar;
    private double _deslocamentoX;
    private double _deslocamentoY;

    public event EventHandler? ArrastoConcluido;
    public event EventHandler<CaixaEditor?>? CaixaEscolhida;

    public EditorEtiqueta()
    {
        var ponteiro = new PointerGestureRecognizer();
        ponteiro.PointerPressed += OnPressed;
        ponteiro.PointerMoved += OnMoved;
        ponteiro.PointerReleased += OnReleased;
        _area.GestureRecognizers.Add(ponteiro);

        var soltar = new DropGestureRecognizer();
        soltar.Drop += OnSoltar;
        _area.GestureRecognizers.Add(soltar);

        Content = new Border
        {
            Stroke = Color.FromArgb("#D0D5DD"),
            StrokeThickness = 1,
            BackgroundColor = Colors.White,
            Padding = 0,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Content = _area
        };
        Redesenhar();
    }

    public ObservableCollection<CaixaEditor>? Caixas
    {
        get => (ObservableCollection<CaixaEditor>?)GetValue(CaixasProperty);
        set => SetValue(CaixasProperty, value);
    }

    public int LarguraMm
    {
        get => (int)GetValue(LarguraMmProperty);
        set => SetValue(LarguraMmProperty, value);
    }

    public int AlturaMm
    {
        get => (int)GetValue(AlturaMmProperty);
        set => SetValue(AlturaMmProperty, value);
    }

    private double Escala => LarguraMm <= 0 ? 1 : LarguraTela / LarguraMm;

    private void TrocarCaixas(ObservableCollection<CaixaEditor>? antigo, ObservableCollection<CaixaEditor>? novo)
    {
        if (antigo is not null)
            antigo.CollectionChanged -= OnColecao;
        _caixas = novo;
        if (novo is not null)
            novo.CollectionChanged += OnColecao;
        Redesenhar();
    }

    private void OnColecao(object? sender, NotifyCollectionChangedEventArgs e) => Redesenhar();

    private void Redesenhar()
    {
        foreach (var caixa in _visuais.Keys.ToList())
            caixa.PropertyChanged -= OnCaixaMudou;
        _visuais.Clear();
        _area.Children.Clear();
        _area.HeightRequest = Math.Max(40, AlturaMm * Escala);
        if (_caixas is null)
            return;

        foreach (var caixa in _caixas)
        {
            caixa.PropertyChanged += OnCaixaMudou;
            var rotulo = new Label
            {
                Text = caixa.Exemplo,
                FontSize = 11,
                TextColor = Color.FromArgb("#10233F"),
                LineBreakMode = LineBreakMode.TailTruncation,
                MaxLines = 3,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                InputTransparent = true
            };
            AplicarAlinhamento(rotulo, caixa);
            var borda = new Border
            {
                Stroke = Color.FromArgb("#1F6FEB"),
                StrokeThickness = caixa == _escolhida ? 2.5 : 1,
                BackgroundColor = Color.FromArgb("#E8F1FF"),
                Padding = new Thickness(2),
                Content = rotulo,
                InputTransparent = true
            };
            var alca = new BoxView
            {
                Color = Color.FromArgb("#1F6FEB"),
                WidthRequest = 10,
                HeightRequest = 10,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.End,
                Margin = new Thickness(0, 0, 2, 2),
                InputTransparent = true
            };
            var grade = new Grid { InputTransparent = true, Children = { borda, alca } };
            _visuais[caixa] = grade;
            _area.Children.Add(grade);
            Posicionar(caixa);
        }
    }

    private void OnCaixaMudou(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not CaixaEditor caixa || !_visuais.TryGetValue(caixa, out var visual))
            return;
        if (e.PropertyName is nameof(CaixaEditor.Xmm) or nameof(CaixaEditor.Ymm) or nameof(CaixaEditor.LarguraMm) or nameof(CaixaEditor.AlturaMm))
            Posicionar(caixa);
        else if (visual is Grid grade && grade.Children[0] is Border borda && borda.Content is Label rotulo)
        {
            if (e.PropertyName == nameof(CaixaEditor.Exemplo))
                rotulo.Text = caixa.Exemplo;
            else if (e.PropertyName is nameof(CaixaEditor.Horizontal) or nameof(CaixaEditor.Vertical))
                AplicarAlinhamento(rotulo, caixa);
        }
    }

    private static void AplicarAlinhamento(Label rotulo, CaixaEditor caixa)
    {
        rotulo.HorizontalTextAlignment = caixa.Horizontal switch
        {
            AlinhamentoHorizontal.Centro => TextAlignment.Center,
            AlinhamentoHorizontal.Direita => TextAlignment.End,
            _ => TextAlignment.Start
        };
        rotulo.VerticalTextAlignment = caixa.Vertical switch
        {
            AlinhamentoVertical.Topo => TextAlignment.Start,
            AlinhamentoVertical.Fundo => TextAlignment.End,
            _ => TextAlignment.Center
        };
    }

    private void Posicionar(CaixaEditor caixa)
    {
        if (!_visuais.TryGetValue(caixa, out var visual))
            return;
        var escala = Escala;
        AbsoluteLayout.SetLayoutFlags(visual, AbsoluteLayoutFlags.None);
        AbsoluteLayout.SetLayoutBounds(visual, new Rect(caixa.Xmm * escala, caixa.Ymm * escala, Math.Max(8, caixa.LarguraMm * escala), Math.Max(8, caixa.AlturaMm * escala)));
    }

    private void OnPressed(object? sender, PointerEventArgs e)
    {
        var ponto = e.GetPosition(_area);
        if (ponto is null)
            return;
        var achada = CaixaEm(ponto.Value);
        _ativo = achada?.Caixa;
        _pressionado = _ativo is not null;
        _redimensionar = achada?.Alca == true;
        Escolher(_ativo);
        if (_ativo is null)
            return;
        var escala = Escala;
        _deslocamentoX = ponto.Value.X / escala - _ativo.Xmm;
        _deslocamentoY = ponto.Value.Y / escala - _ativo.Ymm;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (!_pressionado || _ativo is null)
            return;
        var ponto = e.GetPosition(_area);
        if (ponto is null)
            return;
        var escala = Escala;
        if (_redimensionar)
        {
            var largura = Math.Max(RetanguloMm.Minimo, (decimal)(ponto.Value.X / escala - _ativo.Xmm));
            var altura = Math.Max(RetanguloMm.Minimo, (decimal)(ponto.Value.Y / escala - _ativo.Ymm));
            var retangulo = RetanguloMm.Encaixar((decimal)_ativo.Xmm, (decimal)_ativo.Ymm, largura, altura, LarguraMm, AlturaMm);
            Aplicar(_ativo, retangulo);
            return;
        }

        var x = (decimal)(ponto.Value.X / escala - _deslocamentoX);
        var y = (decimal)(ponto.Value.Y / escala - _deslocamentoY);
        Aplicar(_ativo, RetanguloMm.Encaixar(x, y, (decimal)_ativo.LarguraMm, (decimal)_ativo.AlturaMm, LarguraMm, AlturaMm));
    }

    private void OnReleased(object? sender, PointerEventArgs e)
    {
        if (_pressionado && _ativo is not null)
            ArrastoConcluido?.Invoke(this, EventArgs.Empty);
        _pressionado = false;
        _ativo = null;
    }

    private void OnSoltar(object? sender, DropEventArgs e)
    {
        if (!e.Data.Properties.TryGetValue("propriedade", out var valor))
            return;
        if (!Enum.TryParse<PropriedadeEtiqueta>(valor?.ToString(), out var propriedade))
            return;
        var ponto = e.GetPosition(_area) ?? new Point(8, 8);
        if (BindingContext is not EtiquetasViewModel modelo)
            return;
        var antes = _caixas?.Count ?? 0;
        modelo.Soltar(propriedade, ponto.X / Escala, ponto.Y / Escala);
        if (_caixas is not null && _caixas.Count > antes)
            Escolher(_caixas[^1]);
    }

    private void Escolher(CaixaEditor? caixa)
    {
        _escolhida = caixa;
        foreach (var par in _visuais)
        {
            if (par.Value is Grid grade && grade.Children[0] is Border borda)
                borda.StrokeThickness = par.Key == caixa ? 2.5 : 1;
        }

        CaixaEscolhida?.Invoke(this, caixa);
    }

    private (CaixaEditor Caixa, bool Alca)? CaixaEm(Point ponto)
    {
        if (_caixas is null)
            return null;
        for (var i = _caixas.Count - 1; i >= 0; i--)
        {
            var caixa = _caixas[i];
            var escala = Escala;
            var retangulo = new Rect(caixa.Xmm * escala, caixa.Ymm * escala, caixa.LarguraMm * escala, caixa.AlturaMm * escala);
            if (!retangulo.Contains(ponto))
                continue;
            var canto = new Rect(retangulo.Right - Alca, retangulo.Bottom - Alca, Alca, Alca);
            return (caixa, canto.Contains(ponto));
        }

        return null;
    }

    private static void Aplicar(CaixaEditor caixa, RetanguloMm retangulo)
    {
        caixa.Xmm = (double)retangulo.X;
        caixa.Ymm = (double)retangulo.Y;
        caixa.LarguraMm = (double)retangulo.Largura;
        caixa.AlturaMm = (double)retangulo.Altura;
    }
}
