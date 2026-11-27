using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class FidelidadePage : ContentPage
{
    public FidelidadePage(FidelidadeViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
