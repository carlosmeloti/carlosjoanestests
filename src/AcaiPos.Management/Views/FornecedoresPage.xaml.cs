using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class FornecedoresPage : ContentPage
{
    public FornecedoresPage(FornecedoresViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
