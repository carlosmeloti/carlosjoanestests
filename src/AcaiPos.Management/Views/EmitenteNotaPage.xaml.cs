using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class EmitenteNotaPage : ContentPage
{
    public EmitenteNotaPage(EmitenteNotaViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
