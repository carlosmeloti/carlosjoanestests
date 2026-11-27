using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AcaiPos.PreVenda;

public partial class MainWindow : Window
{
    public MainWindow(PreVendaViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void TelaPedidos_OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true)
            return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (TelaPedidos.IsVisible)
                BuscaPedido.Focus();
        }), DispatcherPriority.Background);
    }

    private const double LarguraMinimaGrade = 986;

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
        if (e.Key != Key.Down || DataContext is not PreVendaViewModel pedidos || pedidos.DetalhePedidoVisivel || pedidos.PedidosGrade.Count == 0)
            return;

        e.Handled = true;
        pedidos.MoverGradePedido(1);
        var lista = ListaPedidosVisivel(pedidos);
        lista.Focus();
        if (lista.SelectedItem is not null)
            lista.ScrollIntoView(lista.SelectedItem);
    }

    private void ListaPedidos_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not PreVendaViewModel pedidos || pedidos.DetalhePedidoVisivel)
            return;

        var passo = pedidos.ExibirPedidosEmBlocos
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
        if (passo < 0 && !pedidos.MoverGradePedido(passo))
        {
            BuscaPedido.Focus();
            return;
        }

        if (passo > 0)
            pedidos.MoverGradePedido(passo);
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
        if (DataContext is not PreVendaViewModel pedidos || pedidos.IndiceGradePedido < 0 || pedidos.IndiceGradePedido >= pedidos.PedidosGrade.Count)
            return;

        var linha = LinhaDoClique(e.OriginalSource as DependencyObject);
        if (linha is null || linha.Origem.Id != pedidos.PedidosGrade[pedidos.IndiceGradePedido].Origem.Id)
            return;

        pedidos.DetalhePedidoCommand.Execute(linha);
    }

    private ListBox ListaPedidosVisivel(PreVendaViewModel pedidos) => pedidos.ExibirPedidosEmBlocos ? BlocosPedidos : GradePedidos;

    private static LinhaPedidoPreVenda? LinhaDoClique(DependencyObject? origem)
    {
        while (origem is not null && origem is not ListBoxItem)
            origem = VisualTreeHelper.GetParent(origem);
        return (origem as ListBoxItem)?.DataContext as LinhaPedidoPreVenda;
    }
}
