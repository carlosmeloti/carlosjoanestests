using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class ImpressaoEtiquetaPage : ContentPage
{
    public ImpressaoEtiquetaPage(ImpressaoEtiquetaViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ImpressaoEtiquetaViewModel impressao)
            _ = impressao.CarregarCommand.ExecuteAsync(null);
    }
}
