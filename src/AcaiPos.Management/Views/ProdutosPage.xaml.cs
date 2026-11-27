using System.Reflection;
using System.Runtime.InteropServices;
using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class ProdutosPage : ContentPage
{
    private bool _arrastando;
    private bool _usuarioAjustou;
    private double _origem;
    private double _alturaCadastro;
    private bool _ponteiroLigado;
    private bool _cursorAjuste;

    public ProdutosPage(ProdutosViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        HandlerChanged += (_, _) => LigarJanela();
        Grade.SizeChanged += (_, _) => AjustarAlturaInicial();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ProdutosViewModel produtos)
            _ = produtos.CarregarFiscalAsync();
    }

    private void LigarJanela()
    {
        if (_ponteiroLigado || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return;

        _ponteiroLigado = true;
        var raiz = (Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content as Microsoft.UI.Xaml.UIElement ?? pagina;
        var ajuste = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeNorthSouth);
        var seta = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            var y = args.GetCurrentPoint(pagina).Position.Y;
            var sobre = SobreDivisoria(y);
            if (sobre || _arrastando)
            {
                MostrarCursor(CursorAjuste);
                DefinirCursor(pagina, ajuste);
                _cursorAjuste = true;
            }
            else if (_cursorAjuste)
            {
                MostrarCursor(CursorSeta);
                DefinirCursor(pagina, seta);
                _cursorAjuste = false;
            }

            if (!_arrastando)
                return;

            AplicarAltura(_alturaCadastro + (y - _origem));
            args.Handled = true;
        }), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            var y = args.GetCurrentPoint(pagina).Position.Y;
            if (!SobreDivisoria(y))
                return;

            _arrastando = true;
            _usuarioAjustou = true;
            _origem = y;
            _alturaCadastro = CadastroPainel.Height;
            raiz.CapturePointer(args.Pointer);
            args.Handled = true;
        }), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            if (!_arrastando)
                return;

            _arrastando = false;
            raiz.ReleasePointerCaptures();
            args.Handled = true;
        }), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerCanceledEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => _arrastando = false), true);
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

    private void AplicarAltura(double altura)
    {
        var util = AlturaUtil();
        var limite = Math.Max(160, util - 160);
        Grade.RowDefinitions[0].Height = new GridLength(Math.Clamp(altura, 160, limite));
    }

    private double AlturaUtil() => Grade.Height - Grade.Padding.Top - Grade.Padding.Bottom - 16;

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

    [DllImport("user32.dll", EntryPoint = "SetCursor")]
    private static extern IntPtr DefinirCursorWin32(IntPtr hCursor);

    [DllImport("user32.dll", EntryPoint = "LoadCursorW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CarregarCursorWin32(IntPtr hInstance, IntPtr lpCursorName);
}
