using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AcaiPos.Desktop.ViewModels;

namespace AcaiPos.Desktop.Views;

public partial class PedidosView : UserControl
{
    private const double LarguraMinimaGrade = 1194;

    public PedidosView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
                return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (IsVisible)
                    BuscaPedido.Focus();
            }), DispatcherPriority.Background);
        };
    }

    private void GradePedidos_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0)
            return;
        var largura = Math.Max(e.NewSize.Width, LarguraMinimaGrade);
        if (double.IsNaN(FaixaCabecalho.Width) || Math.Abs(FaixaCabecalho.Width - largura) > 0.5)
            FaixaCabecalho.Width = largura;
    }

    private void GradePedidos_OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.HorizontalChange != 0)
            RolagemCabecalho.ScrollToHorizontalOffset(e.HorizontalOffset);
    }

    private void BuscaPedido_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down || DataContext is not PedidosViewModel pedidos || pedidos.DetalheVisivel || pedidos.Linhas.Count == 0)
            return;

        e.Handled = true;
        pedidos.MoverGrade(1);
        var lista = ListaVisivel(pedidos);
        lista.Focus();
        if (lista.SelectedItem is not null)
            lista.ScrollIntoView(lista.SelectedItem);
    }

    private void ListaPedidos_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not PedidosViewModel pedidos || pedidos.DetalheVisivel)
            return;

        var passo = pedidos.ExibirBlocos
            ? e.Key switch
            {
                Key.Down => 4,
                Key.Up => -4,
                Key.Right => 1,
                Key.Left => -1,
                _ => 0
            }
            : e.Key switch
            {
                Key.Down => 1,
                Key.Up => -1,
                _ => 0
            };
        if (passo == 0)
            return;

        e.Handled = true;
        if (passo < 0 && !pedidos.MoverGrade(passo))
        {
            BuscaPedido.Focus();
            return;
        }

        if (passo > 0)
            pedidos.MoverGrade(passo);
        var lista = (ListBox)sender;
        if (lista.SelectedItem is not null)
            lista.ScrollIntoView(lista.SelectedItem);
    }

    private void ListaPedidos_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox lista || lista.SelectedItem is null || !lista.IsVisible)
            return;
        lista.Dispatcher.BeginInvoke(() =>
        {
            if (lista.SelectedItem is not null)
                lista.ScrollIntoView(lista.SelectedItem);
        }, DispatcherPriority.Background);
    }

    private void BlocosPedidos_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not PedidosViewModel pedidos || pedidos.IndiceGrade < 0 || pedidos.IndiceGrade >= pedidos.Linhas.Count)
            return;

        var linha = LinhaDoClique(e.OriginalSource as DependencyObject);
        if (linha is null || linha.Origem.Id != pedidos.Linhas[pedidos.IndiceGrade].Origem.Id)
            return;

        pedidos.DetalheCommand.Execute(linha);
    }

    private ListBox ListaVisivel(PedidosViewModel pedidos) => pedidos.ExibirBlocos ? BlocosPedidos : GradePedidos;

    private static PedidoLinha? LinhaDoClique(DependencyObject? origem)
    {
        while (origem is not null && origem is not ListBoxItem)
            origem = VisualTreeHelper.GetParent(origem);
        return (origem as ListBoxItem)?.DataContext as PedidoLinha;
    }
}
