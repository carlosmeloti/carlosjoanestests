using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class FiscalPage : ContentPage
{
    public FiscalPage(FiscalViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    private async void OnEscolherLogo(object? sender, EventArgs e)
    {
        var arquivo = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Logo da loja",
            FileTypes = FilePickerFileType.Images
        });
        if (arquivo is null || BindingContext is not FiscalViewModel fiscal)
            return;

        await using var fluxo = await arquivo.OpenReadAsync();
        await fiscal.PrepararLogoAsync(fluxo);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is FiscalViewModel fiscal)
            _ = fiscal.CarregarCommand.ExecuteAsync(null);
    }
}
