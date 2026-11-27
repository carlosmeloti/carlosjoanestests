using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class ClientesPage : ContentPage
{
    public ClientesPage(ClientesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
