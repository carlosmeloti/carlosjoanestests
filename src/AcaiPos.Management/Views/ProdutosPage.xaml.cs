using System.Reflection;
using System.Runtime.InteropServices;
using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class ProdutosPage : ContentPage
{
    private bool _arrastando;
    private bool _usuarioAjustou;
    private double _origemTela;
    private double _alturaCadastro;
    private double _escala = 1;
    private bool _ponteiroLigado;
    private bool _cursorAjuste;
    private bool _teclasTermo;
    private bool _teclasPagina;
    private IDispatcherTimer? _arraste;

    public ProdutosPage(ProdutosViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ProdutosViewModel.LinhaAtual) && viewModel.LinhaAtual is not null)
                ListaProdutos.ScrollTo(viewModel.LinhaAtual, position: ScrollToPosition.MakeVisible, animate: false);
        };
        BuscaProdutos.TermoEntrada.HandlerChanged += (_, _) => LigarTeclasTermo();
        HandlerChanged += (_, _) => LigarJanela();
        Divisoria.HandlerChanged += (_, _) => LigarJanela();
        Grade.SizeChanged += (_, _) => AjustarAlturaInicial();
        SelecionarAba(0);
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_teclasPagina || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return;

        _teclasPagina = true;
        pagina.PreviewKeyDown += (_, args) =>
        {
            if (BindingContext is not ProdutosViewModel viewModel)
                return;
            if (args.OriginalSource is Microsoft.UI.Xaml.Controls.TextBox
                or Microsoft.UI.Xaml.Controls.ComboBox
                or Microsoft.UI.Xaml.Controls.RadioButton)
                return;

            var passo = args.Key switch
            {
                Windows.System.VirtualKey.Down => 1,
                Windows.System.VirtualKey.Up => -1,
                _ => 0
            };
            if (passo == 0)
                return;

            args.Handled = true;
            viewModel.MoverLinha(passo);
        };
    }

    private void OnLinhaTocada(object? sender, TappedEventArgs e)
    {
        Dispatcher.Dispatch(() =>
        {
            if (ListaProdutos.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Control lista)
                return;

            lista.IsTabStop = true;
            lista.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        });
    }

    private void LigarTeclasTermo()
    {
        if (_teclasTermo || BuscaProdutos.TermoEntrada.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.TextBox caixa)
            return;

        _teclasTermo = true;
        caixa.PreviewKeyDown += (_, args) =>
        {
            if (BindingContext is not ProdutosViewModel viewModel)
                return;

            var passo = args.Key switch
            {
                Windows.System.VirtualKey.Down => 1,
                Windows.System.VirtualKey.Up => -1,
                _ => 0
            };
            if (passo == 0)
                return;

            args.Handled = true;
            viewModel.MoverLinha(passo);
        };
    }

    private void MostrarCadastro(object? sender, TappedEventArgs e) => SelecionarAba(0);

    private void MostrarFisco(object? sender, TappedEventArgs e) => SelecionarAba(1);

    private void MostrarImagens(object? sender, TappedEventArgs e) => SelecionarAba(2);

    private async void OnIncluirImagem(object? sender, EventArgs e)
    {
        var arquivos = await FilePicker.Default.PickMultipleAsync(new PickOptions
        {
            PickerTitle = "Imagens do produto",
            FileTypes = FilePickerFileType.Images
        });
        if (arquivos is null || BindingContext is not ProdutosViewModel produtos)
            return;

        var fluxos = new List<Stream>();
        try
        {
            foreach (var arquivo in arquivos)
                fluxos.Add(await arquivo.OpenReadAsync());
            await produtos.IncluirArquivosAsync(fluxos);
        }
        finally
        {
            foreach (var fluxo in fluxos)
                await fluxo.DisposeAsync();
        }
    }

    private void SelecionarAba(int aba)
    {
        PainelCadastro.IsVisible = aba == 0;
        PainelFisco.IsVisible = aba == 1;
        PainelImagens.IsVisible = aba == 2;
        MarcarAba(RotuloCadastro, MarcaCadastro, aba == 0);
        MarcarAba(RotuloFisco, MarcaFisco, aba == 1);
        MarcarAba(RotuloImagens, MarcaImagens, aba == 2);
    }

    private static void MarcarAba(Label rotulo, BoxView marca, bool ativa)
    {
        rotulo.TextColor = (Color)Application.Current!.Resources[ativa ? "TextPrimary" : "TextMuted"];
        rotulo.FontAttributes = ativa ? FontAttributes.Bold : FontAttributes.None;
        marca.Color = ativa ? (Color)Application.Current.Resources["Accent"] : Colors.Transparent;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ProdutosViewModel produtos)
        {
            _ = produtos.CarregarFiscalAsync();
            _ = produtos.CarregarCategoriasAsync();
        }
    }

    private void LigarJanela()
    {
        if (_ponteiroLigado || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return;

        if (Divisoria.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement divisoria)
            return;

        _ponteiroLigado = true;
        divisoria.ManipulationMode = Microsoft.UI.Xaml.Input.ManipulationModes.None;
        var raiz = (Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content as Microsoft.UI.Xaml.UIElement ?? pagina;
        var ajuste = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeNorthSouth);
        var seta = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
        void Mover(Microsoft.UI.Xaml.Input.PointerRoutedEventArgs args)
        {
            var y = args.GetCurrentPoint(pagina).Position.Y;
            var sobre = SobreDivisoria(y);
            if (sobre || _arrastando)
            {
                MostrarCursor(CursorAjuste);
                DefinirCursor(pagina, ajuste);
                DefinirCursor(divisoria, ajuste);
                _cursorAjuste = true;
            }
            else if (_cursorAjuste)
            {
                MostrarCursor(CursorSeta);
                DefinirCursor(pagina, seta);
                DefinirCursor(divisoria, seta);
                _cursorAjuste = false;
            }

            if (_arrastando)
                args.Handled = true;
        }

        void Soltar() => PararArraste();

        void Iniciar(Microsoft.UI.Xaml.Input.PointerRoutedEventArgs args)
        {
            if (!args.GetCurrentPoint(pagina).Properties.IsLeftButtonPressed)
                return;

            IniciarArraste();
            if (!divisoria.CapturePointer(args.Pointer))
                raiz.CapturePointer(args.Pointer);
            args.Handled = true;
        }

        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) => Mover(args)), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            var y = args.GetCurrentPoint(pagina).Position.Y;
            if (SobreDivisoria(y))
                Iniciar(args);
        }), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            if (!_arrastando)
                return;

            Soltar();
            args.Handled = true;
        }), true);
        divisoria.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) => Mover(args)), true);
        divisoria.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            Iniciar(args);
        }), true);
        divisoria.AddHandler(Microsoft.UI.Xaml.UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            Soltar();
            args.Handled = true;
        }), true);
        divisoria.AddHandler(Microsoft.UI.Xaml.UIElement.PointerCanceledEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => Soltar()), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerCanceledEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => Soltar()), true);
    }

    private void AjustarAlturaInicial()
    {
        if (_usuarioAjustou || Grade.Height <= 0)
            return;

        var util = AlturaUtil();
        if (util < 360)
            return;

        AplicarAltura(util * 0.5);
    }

    private bool SobreDivisoria(double y)
    {
        if (Divisoria.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement divisoria
            || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return false;

        var origem = divisoria.TransformToVisual(pagina).TransformPoint(new Windows.Foundation.Point(0, 0));
        return y >= origem.Y - 8 && y <= origem.Y + divisoria.ActualHeight + 8;
    }

    private void IniciarArraste()
    {
        if (_arrastando)
            return;

        _arrastando = true;
        _usuarioAjustou = true;
        _alturaCadastro = AlturaAtual();
        _origemTela = CursorTelaY();
        _escala = Escala();
        CadastroPainel.InputTransparent = true;
        ListaPainel.InputTransparent = true;
        _arraste ??= CriarArraste();
        _arraste.Start();
    }

    private void PararArraste()
    {
        if (!_arrastando)
            return;

        _arrastando = false;
        _arraste?.Stop();
        CadastroPainel.InputTransparent = false;
        ListaPainel.InputTransparent = false;
        if (Divisoria.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement divisoria)
            divisoria.ReleasePointerCaptures();
        if ((Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content is Microsoft.UI.Xaml.UIElement raiz)
            raiz.ReleasePointerCaptures();
    }

    private IDispatcherTimer CriarArraste()
    {
        var timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16);
        timer.IsRepeating = true;
        timer.Tick += (_, _) =>
        {
            if ((GetAsyncKeyState(1) & 0x8000) == 0)
            {
                PararArraste();
                return;
            }

            AplicarAltura(_alturaCadastro + (CursorTelaY() - _origemTela) / _escala);
        };
        return timer;
    }

    private double AlturaAtual()
    {
        var util = AlturaUtil();
        var teto = Math.Max(160, util - 160);
        var linha = Grade.RowDefinitions[0].Height;
        var atual = linha.IsAbsolute && linha.Value > 0
            ? linha.Value
            : CadastroPainel.Handler?.PlatformView is Microsoft.UI.Xaml.FrameworkElement painel && painel.ActualHeight > 0
                ? painel.ActualHeight
                : util * 0.5;

        return Math.Clamp(atual, 160, teto);
    }

    private void AplicarAltura(double altura)
    {
        var util = AlturaUtil();
        if (util <= 320)
            return;

        var limite = util - 160;
        var alturaLinha = Math.Clamp(altura, 160, limite);
        var linha = Grade.RowDefinitions[0];
        if (linha.Height.IsAbsolute && Math.Abs(linha.Height.Value - alturaLinha) < 0.5)
            return;

        linha.Height = new GridLength(alturaLinha, GridUnitType.Absolute);
        Grade.InvalidateMeasure();
    }

    private double AlturaUtil() => Grade.Height - Grade.Padding.Top - Grade.Padding.Bottom - 16;

    private double Escala()
    {
        var escala = (Handler?.PlatformView as Microsoft.UI.Xaml.UIElement)?.XamlRoot?.RasterizationScale ?? 1;
        return escala > 0 ? escala : 1;
    }

    private static double CursorTelaY()
    {
        GetCursorPos(out var ponto);
        return ponto.Y;
    }

    private static void DefinirCursor(Microsoft.UI.Xaml.UIElement elemento, Microsoft.UI.Input.InputCursor cursor)
    {
        typeof(Microsoft.UI.Xaml.UIElement)
            .GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic)?
            .SetValue(elemento, cursor);
    }

    private static readonly IntPtr CursorAjuste = CarregarCursor(32645);
    private static readonly IntPtr CursorSeta = CarregarCursor(32512);

    private static void MostrarCursor(IntPtr cursor) => DefinirCursorWin32(cursor);

    private static IntPtr CarregarCursor(int identificador) => CarregarCursorWin32(IntPtr.Zero, new IntPtr(identificador));

    [StructLayout(LayoutKind.Sequential)]
    private struct PontoTela
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", EntryPoint = "GetCursorPos")]
    private static extern bool GetCursorPos(out PontoTela ponto);

    [DllImport("user32.dll", EntryPoint = "GetAsyncKeyState")]
    private static extern short GetAsyncKeyState(int tecla);

    [DllImport("user32.dll", EntryPoint = "SetCursor")]
    private static extern IntPtr DefinirCursorWin32(IntPtr hCursor);

    [DllImport("user32.dll", EntryPoint = "LoadCursorW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CarregarCursorWin32(IntPtr hInstance, IntPtr lpCursorName);
}
