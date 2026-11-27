using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinBorder = Microsoft.UI.Xaml.Controls.Border;
using WinColuna = Microsoft.UI.Xaml.Controls.ColumnDefinition;
using WinGrid = Microsoft.UI.Xaml.Controls.Grid;
using WinH = Microsoft.UI.Xaml.HorizontalAlignment;
using WinLinha = Microsoft.UI.Xaml.Controls.RowDefinition;
using WinMedida = Microsoft.UI.Xaml.GridLength;
using WinPincel = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WinUnidade = Microsoft.UI.Xaml.GridUnitType;
using WinV = Microsoft.UI.Xaml.VerticalAlignment;
using WinMargem = Microsoft.UI.Xaml.Thickness;

namespace AcaiPos.Contador.WinUI;

static class BarraJanela
{
    private const int MensagemArraste = 0xA1;
    private const int AreaTitulo = 2;

    private static bool _sistemaOculto;
    private static bool _estadoLigado;
    private static FontIcon? _glifoMaximizar;
    private static OverlappedPresenter? _apresentador;
    private static Microsoft.UI.Xaml.Window? _janelaNativa;
    private static FrameworkElement? _minimizar;
    private static FrameworkElement? _maximizar;
    private static FrameworkElement? _fechar;

    public static void Aplicar(Microsoft.Maui.Controls.Window janela)
    {
        if (janela.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativa)
            return;

        Montar(nativa);
        nativa.DispatcherQueue.TryEnqueue(() => Montar(nativa));
    }

    private static void Montar(Microsoft.UI.Xaml.Window nativa)
    {
        OcultarBarraDoSistema(nativa);
        if (nativa.Content is WinGrid { Name: "MolduraContador" } || nativa.Content is not FrameworkElement conteudo)
            return;

        var faixa = CriarFaixa(nativa);
        var moldura = new WinGrid { Name = "MolduraContador", Background = Pincel(0x0F, 0x14, 0x19) };
        moldura.RowDefinitions.Add(new WinLinha { Height = WinMedida.Auto });
        moldura.RowDefinitions.Add(new WinLinha { Height = new WinMedida(1, WinUnidade.Star) });
        WinGrid.SetRow(faixa, 0);
        WinGrid.SetRow(conteudo, 1);

        nativa.Content = null;
        moldura.Children.Add(faixa);
        moldura.Children.Add(conteudo);
        nativa.Content = moldura;
        faixa.Loaded += (_, _) => DefinirRegioes();
        faixa.SizeChanged += (_, _) => DefinirRegioes();
        DefinirRegioes();
    }

    private static void OcultarBarraDoSistema(Microsoft.UI.Xaml.Window nativa)
    {
        if (nativa.AppWindow.Presenter is not OverlappedPresenter apresentador)
            return;

        _apresentador = apresentador;
        _janelaNativa = nativa;
        if (!_sistemaOculto)
        {
            apresentador.SetBorderAndTitleBar(true, false);
            apresentador.IsMinimizable = true;
            apresentador.IsMaximizable = true;
            apresentador.IsResizable = true;
            _sistemaOculto = true;
        }

        if (_estadoLigado)
            return;

        _estadoLigado = true;
        nativa.SizeChanged += (_, _) => DefinirRegioes();
        nativa.AppWindow.Changed += (_, args) =>
        {
            if (args.DidPresenterChange)
            {
                AtualizarMaximizar();
                DefinirRegioes();
            }
        };
    }

    private static WinGrid CriarFaixa(Microsoft.UI.Xaml.Window nativa)
    {
        var faixa = new WinGrid { Height = 36, Background = Pincel(0x0F, 0x14, 0x19) };
        faixa.ColumnDefinitions.Add(new WinColuna { Width = new WinMedida(1, WinUnidade.Star) });
        faixa.ColumnDefinitions.Add(new WinColuna { Width = WinMedida.Auto });

        var arraste = new WinGrid { Background = Pincel(0x0F, 0x14, 0x19) };
        arraste.Children.Add(new TextBlock
        {
            Text = "AcaiPos Contador",
            Foreground = Pincel(0xF4, 0xF1, 0xEC),
            FontSize = 13,
            VerticalAlignment = WinV.Center,
            Margin = new WinMargem(14, 0, 0, 0)
        });
        arraste.PointerPressed += (_, args) => Arrastar(nativa, args);
        arraste.DoubleTapped += (_, _) => AlternarMaximizar();
        WinGrid.SetColumn(arraste, 0);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = WinV.Stretch };
        _minimizar = CriarBotao("\uE921", false, () => _apresentador?.Minimize());
        botoes.Children.Add(_minimizar);
        _glifoMaximizar = new FontIcon
        {
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            Glyph = GlifoMaximizar(),
            FontSize = 11,
            Foreground = Pincel(0xF4, 0xF1, 0xEC),
            HorizontalAlignment = WinH.Center,
            VerticalAlignment = WinV.Center
        };
        _maximizar = CriarBotao(_glifoMaximizar, false, AlternarMaximizar);
        _fechar = CriarBotao("\uE8BB", true, () => nativa.Close());
        botoes.Children.Add(_maximizar);
        botoes.Children.Add(_fechar);
        WinGrid.SetColumn(botoes, 1);

        faixa.Children.Add(arraste);
        faixa.Children.Add(botoes);
        return faixa;
    }

    private static WinBorder CriarBotao(string glifo, bool fechar, Action clique)
    {
        var icone = new FontIcon
        {
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            Glyph = glifo,
            FontSize = 11,
            Foreground = Pincel(0xF4, 0xF1, 0xEC),
            HorizontalAlignment = WinH.Center,
            VerticalAlignment = WinV.Center
        };
        return CriarBotao(icone, fechar, clique);
    }

    private static WinBorder CriarBotao(FontIcon icone, bool fechar, Action clique)
    {
        var repouso = Pincel(0x0F, 0x14, 0x19);
        var hover = fechar ? Pincel(0xE1, 0x5B, 0x64) : Pincel(0x2A, 0x36, 0x42);
        var zona = new WinBorder
        {
            Width = 46,
            Height = 36,
            Background = repouso,
            Child = icone
        };
        zona.PointerEntered += (_, _) => zona.Background = hover;
        zona.PointerExited += (_, _) => zona.Background = repouso;
        zona.PointerPressed += (_, args) =>
        {
            if (!args.GetCurrentPoint(zona).Properties.IsLeftButtonPressed)
                return;

            args.Handled = true;
            zona.Background = fechar ? Pincel(0xC4, 0x45, 0x4E) : Pincel(0x22, 0x2C, 0x36);
            clique();
        };
        zona.PointerReleased += (_, _) => zona.Background = hover;
        return zona;
    }

    private static void DefinirRegioes()
    {
        if (_janelaNativa is null)
            return;

        var minimizar = Medir(_minimizar);
        var maximizar = Medir(_maximizar);
        var fechar = Medir(_fechar);
        if (minimizar.Width <= 0 || maximizar.Width <= 0 || fechar.Width <= 0)
            return;

        var entrada = Microsoft.UI.Input.InputNonClientPointerSource.GetForWindowId(_janelaNativa.AppWindow.Id);
        entrada.SetRegionRects(Microsoft.UI.Input.NonClientRegionKind.Passthrough, new[] { minimizar, maximizar, fechar });
    }

    private static global::Windows.Graphics.RectInt32 Medir(FrameworkElement? zona)
    {
        if (zona is null || zona.XamlRoot is null || zona.ActualWidth <= 0)
            return default;

        var escala = zona.XamlRoot.RasterizationScale;
        var origem = zona.TransformToVisual(null).TransformPoint(new global::Windows.Foundation.Point(0, 0));
        return new global::Windows.Graphics.RectInt32
        {
            X = (int)Math.Round(origem.X * escala),
            Y = (int)Math.Round(origem.Y * escala),
            Width = (int)Math.Round(zona.ActualWidth * escala),
            Height = (int)Math.Round(zona.ActualHeight * escala)
        };
    }

    private static void AlternarMaximizar()
    {
        if (_apresentador is null)
            return;

        if (_apresentador.State == OverlappedPresenterState.Maximized)
            _apresentador.Restore();
        else
            _apresentador.Maximize();

        AtualizarMaximizar();
    }

    private static void AtualizarMaximizar()
    {
        if (_glifoMaximizar is not null)
            _glifoMaximizar.Glyph = GlifoMaximizar();
    }

    private static string GlifoMaximizar() =>
        _apresentador?.State == OverlappedPresenterState.Maximized ? "\uE923" : "\uE922";

    private static void Arrastar(Microsoft.UI.Xaml.Window nativa, PointerRoutedEventArgs args)
    {
        if (!args.GetCurrentPoint(nativa.Content).Properties.IsLeftButtonPressed)
            return;

        var alca = WinRT.Interop.WindowNative.GetWindowHandle(nativa);
        SoltarCaptura();
        EnviarMensagem(alca, MensagemArraste, AreaTitulo, 0);
    }

    private static WinPincel Pincel(byte vermelho, byte verde, byte azul) =>
        new(global::Windows.UI.Color.FromArgb(255, vermelho, verde, azul));

    [DllImport("user32.dll", EntryPoint = "ReleaseCapture")]
    private static extern bool SoltarCaptura();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr EnviarMensagem(IntPtr hWnd, int msg, int wParam, int lParam);
}
