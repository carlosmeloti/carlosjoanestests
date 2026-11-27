using AcaiPos.Domain.Etiquetas;
using AcaiPos.Management.ViewModels;

namespace AcaiPos.Management.Views;

public partial class EtiquetasPage : ContentPage
{
    public EtiquetasPage(EtiquetasViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        Editor.ArrastoConcluido += (_, _) => viewModel.ConcluirArrasto();
        Editor.CaixaEscolhida += (_, caixa) => viewModel.EscolherCaixa(caixa);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is EtiquetasViewModel etiquetas)
            _ = etiquetas.CarregarCommand.ExecuteAsync(null);
    }

    private void OnArrastarPropriedade(object? sender, DragStartingEventArgs e)
    {
        var contexto = (sender as BindableObject)?.BindingContext
            ?? (sender as Element)?.Parent?.BindingContext;
        if (contexto is not PropriedadeDisponivel item)
            return;
        e.Data.Properties["propriedade"] = item.Propriedade.ToString();
    }
}
