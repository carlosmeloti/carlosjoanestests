using AcaiPos.Management.Services;
using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class ItemNotaPage : ContentPage
{
    public ItemNotaPage(ItemNotaViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    private async void OnVincular(object? sender, EventArgs e)
    {
        if (BindingContext is not ItemNotaViewModel item || sender is not Button botao || botao.CommandParameter is not ProdutoBuscaNota produto)
            return;
        if (!item.PrecisaConfirmar(produto))
            return;
        if (await DisplayAlert("Vincular item", item.AvisoVinculo, "Substituir", "Cancelar"))
            item.ConfirmarVinculo();
    }
}
