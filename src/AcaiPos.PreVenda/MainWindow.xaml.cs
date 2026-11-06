using System.Windows;

namespace AcaiPos.PreVenda;

public partial class MainWindow : Window
{
    public MainWindow(PreVendaViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
