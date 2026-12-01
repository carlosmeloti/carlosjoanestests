using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class CategoriasPage : ContentPage
{
    public CategoriasPage(CategoriasViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
