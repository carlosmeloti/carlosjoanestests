using AcaiPos.Contador.ViewModels;

namespace AcaiPos.Contador.Views;

public partial class InicioPage : ContentPage
{
    public InicioPage(InicioViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        HandlerChanged += (_, _) => LigarSoltura();
    }

    private bool _solturaLigada;

    private void LigarSoltura()
    {
        if (_solturaLigada || ZonaCertificado.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement zona)
            return;

        _solturaLigada = true;

        zona.AllowDrop = true;
        zona.DragOver += (_, args) =>
        {
            args.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
            args.Handled = true;
        };
        zona.Drop += async (_, args) =>
        {
            if (!args.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                return;

            var itens = await args.DataView.GetStorageItemsAsync();
            var arquivo = itens.OfType<Windows.Storage.StorageFile>()
                .FirstOrDefault(item => item.FileType.Equals(".pfx", StringComparison.OrdinalIgnoreCase)
                    || item.FileType.Equals(".p12", StringComparison.OrdinalIgnoreCase));
            if (arquivo is not null && BindingContext is InicioViewModel viewModel)
                viewModel.DefinirArquivo(arquivo.Path);
        };
    }
}
