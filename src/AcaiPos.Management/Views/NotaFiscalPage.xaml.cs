using AcaiPos.Management.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AcaiPos.Management.Views;

public partial class NotaFiscalPage : ContentPage
{
    private const double AlturaLinha = 64;
    private bool _tecladoLigado;

    public NotaFiscalPage(NotaFiscalViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        ListaHost.SizeChanged += (_, _) => AjustarPagina();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is NotaFiscalViewModel nota)
            _ = nota.CarregarEanPadraoAsync();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_tecladoLigado || Handler?.PlatformView is not UIElement elemento)
            return;
        elemento.PreviewKeyDown += OnTecla;
        _tecladoLigado = true;
    }

    private void OnTecla(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Up or VirtualKey.Down))
            return;
        if (e.OriginalSource is Microsoft.UI.Xaml.Controls.TextBox)
            return;
        if (BindingContext is not NotaFiscalViewModel nota)
            return;
        nota.MoverSelecao(e.Key == VirtualKey.Down ? 1 : -1);
        e.Handled = true;
    }

    private void AjustarPagina()
    {
        if (BindingContext is not NotaFiscalViewModel nota || ListaHost.Height <= 1)
            return;
        nota.DefinirTamanhoPagina(Math.Max(4, (int)Math.Floor(ListaHost.Height / AlturaLinha)));
    }

    private async void OnConfirmar(object? sender, EventArgs e)
    {
        if (BindingContext is not NotaFiscalViewModel nota || !nota.PodeConfirmar)
            return;
        if (!await DisplayAlert("Receber nota", nota.PerguntaRecebimento, "Confirmar", "Voltar"))
            return;
        await nota.ConfirmarCommand.ExecuteAsync(null);
    }

    private async void OnCancelar(object? sender, EventArgs e)
    {
        if (BindingContext is not NotaFiscalViewModel nota || !nota.PodeCancelar)
            return;
        if (!await DisplayAlert("Cancelar recebimento", nota.PerguntaCancelamento, "Cancelar recebimento", "Voltar"))
            return;
        await nota.CancelarCommand.ExecuteAsync(null);
    }
}
