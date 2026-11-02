using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace AcaiPos.Desktop.Behaviors;

/// <summary>
/// Campo decimal livre: aceita dígitos e uma vírgula. O ponto do teclado vira vírgula.
/// </summary>
public static class EntradaDecimal
{
    public const int CasasDecimais = 3;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(EntradaDecimal),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element)
        => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value)
        => element.SetValue(IsEnabledProperty, value);

    public static void Inserir(TextBox box, string texto)
    {
        if (box.IsReadOnly || string.IsNullOrEmpty(texto))
            return;

        var entrada = texto == "." ? "," : texto;
        if (entrada.Length != 1)
            return;

        var caractere = entrada[0];
        if (caractere != ',' && !char.IsDigit(caractere))
            return;

        var atual = (box.Text ?? string.Empty).Replace('.', ',');
        var inicio = Math.Clamp(box.SelectionStart, 0, atual.Length);
        var selecionado = Math.Clamp(box.SelectionLength, 0, atual.Length - inicio);
        var semSelecao = atual.Remove(inicio, selecionado);

        if (caractere == ',')
        {
            if (semSelecao.Contains(','))
                return;

            var prefixo = inicio == 0 ? "0," : ",";
            Aplicar(box, semSelecao.Insert(inicio, prefixo), inicio + prefixo.Length);
            return;
        }

        var virgula = semSelecao.IndexOf(',');
        if (virgula >= 0 && inicio > virgula && semSelecao.Length - virgula - 1 >= CasasDecimais)
            return;

        Aplicar(box, semSelecao.Insert(inicio, caractere.ToString()), inicio + 1);
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        if (e.NewValue is true)
        {
            textBox.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(textBox, OnPaste);
        }
        else
        {
            textBox.PreviewTextInput -= OnPreviewTextInput;
            DataObject.RemovePastingHandler(textBox, OnPaste);
        }
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox box || box.IsReadOnly)
            return;

        e.Handled = true;
        Inserir(box, e.Text);
    }

    private static void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox box)
            return;

        e.CancelCommand();
        if (box.IsReadOnly)
            return;

        if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText)
            && !e.SourceDataObject.GetDataPresent(DataFormats.Text))
            return;

        var colado = e.SourceDataObject.GetData(DataFormats.UnicodeText) as string
            ?? e.SourceDataObject.GetData(DataFormats.Text) as string;
        if (string.IsNullOrEmpty(colado))
            return;

        foreach (var caractere in colado.Trim())
        {
            if (caractere is '.' or ',' || char.IsDigit(caractere))
                Inserir(box, caractere.ToString());
        }
    }

    private static void Aplicar(TextBox box, string texto, int cursor)
    {
        box.Text = texto;
        Posicionar(box, cursor);
        box.Dispatcher.BeginInvoke(() => Posicionar(box, cursor), DispatcherPriority.ContextIdle);
    }

    private static void Posicionar(TextBox box, int cursor)
    {
        var tamanho = box.Text?.Length ?? 0;
        box.SelectionStart = Math.Clamp(cursor, 0, tamanho);
        box.SelectionLength = 0;
    }
}
