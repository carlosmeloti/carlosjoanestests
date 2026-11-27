using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class UsuariosPage : ContentPage
{
    public UsuariosPage(UsuariosViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
