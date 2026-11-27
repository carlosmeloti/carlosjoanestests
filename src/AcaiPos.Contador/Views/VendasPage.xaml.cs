using System.Reflection;
using System.Runtime.InteropServices;
using AcaiPos.Contador.ViewModels;

namespace AcaiPos.Contador.Views;

public partial class VendasPage : ContentPage
{
    private bool _arrastando;
    private bool _usuarioAjustou;
    private double _origem;
    private double _larguraLista;
    private bool _teclasLigadas;
    private bool _ponteiroLigado;
    private bool _cursorAjuste;

    public VendasPage(VendasViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(VendasViewModel.Selecionada) && viewModel.Selecionada is not null)
                ListaDocumentos.ScrollTo(viewModel.Selecionada, position: ScrollToPosition.MakeVisible, animate: false);
        };
        HandlerChanged += (_, _) => LigarJanela();
        Grade.SizeChanged += (_, _) => AjustarLarguraInicial();
    }

    private void LigarJanela()
    {
        if (Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return;

        if (!_teclasLigadas)
        {
            _teclasLigadas = true;
            pagina.KeyDown += (_, args) =>
            {
                if (BindingContext is not VendasViewModel viewModel)
                    return;

                var passo = args.Key switch
                {
                    Windows.System.VirtualKey.Up => -1,
                    Windows.System.VirtualKey.Down => 1,
                    _ => 0
                };
                if (passo == 0)
                    return;

                args.Handled = true;
                viewModel.Mover(passo);
            };
        }

        if (_ponteiroLigado)
            return;

        _ponteiroLigado = true;
        var raiz = (Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content as Microsoft.UI.Xaml.UIElement ?? pagina;
        var ajuste = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeWestEast);
        var seta = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            var x = args.GetCurrentPoint(pagina).Position.X;
            var sobre = SobreDivisoria(x);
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

            AplicarLargura(_larguraLista + (x - _origem));
            args.Handled = true;
        }), true);
        raiz.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) =>
        {
            var x = args.GetCurrentPoint(pagina).Position.X;
            if (!SobreDivisoria(x))
                return;

            _arrastando = true;
            _usuarioAjustou = true;
            _origem = x;
            _larguraLista = ListaPainel.Width;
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

    private void AjustarLarguraInicial()
    {
        if (_usuarioAjustou || Grade.Width <= 0)
            return;

        var util = Grade.Width - Grade.Padding.Left - Grade.Padding.Right - 16;
        if (util < 560)
            return;

        ListaPainel.WidthRequest = util * 0.58;
    }

    private bool SobreDivisoria(double x)
    {
        if (ListaPainel.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement lista
            || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
            return false;

        var origem = lista.TransformToVisual(pagina).TransformPoint(new Windows.Foundation.Point(0, 0));
        var emenda = origem.X + lista.ActualWidth;
        return x >= emenda - 10 && x <= emenda + 26;
    }

    private void AplicarLargura(double largura)
    {
        var util = Grade.Width - Grade.Padding.Left - Grade.Padding.Right - 16;
        ListaPainel.WidthRequest = Math.Clamp(largura, 280, Math.Max(280, util - 280));
    }

    private static void DefinirCursor(Microsoft.UI.Xaml.UIElement elemento, Microsoft.UI.Input.InputCursor cursor)
    {
        typeof(Microsoft.UI.Xaml.UIElement)
            .GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic)?
            .SetValue(elemento, cursor);
    }

    private static readonly IntPtr CursorAjuste = CarregarCursor(32644);
    private static readonly IntPtr CursorSeta = CarregarCursor(32512);

    private static void MostrarCursor(IntPtr cursor) => DefinirCursorWin32(cursor);

    private static IntPtr CarregarCursor(int identificador) => CarregarCursorWin32(IntPtr.Zero, new IntPtr(identificador));

    [DllImport("user32.dll", EntryPoint = "SetCursor")]
    private static extern IntPtr DefinirCursorWin32(IntPtr hCursor);

    [DllImport("user32.dll", EntryPoint = "LoadCursorW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CarregarCursorWin32(IntPtr hInstance, IntPtr lpCursorName);
}
