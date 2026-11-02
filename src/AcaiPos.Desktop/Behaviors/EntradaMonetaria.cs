using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AcaiPos.Application.Formatting;

namespace AcaiPos.Desktop.Behaviors;

/// <summary>
/// Campo de dinheiro: cada dígito entra pela direita e o texto fica em reais, com vírgula e ponto de milhar.
/// </summary>
public static class EntradaMonetaria
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(EntradaMonetaria),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty PermiteVazioProperty =
        DependencyProperty.RegisterAttached(
            "PermiteVazio",
            typeof(bool),
            typeof(EntradaMonetaria),
            new PropertyMetadata(false));

    public static bool GetIsEnabled(DependencyObject element)
        => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value)
        => element.SetValue(IsEnabledProperty, value);

    public static bool GetPermiteVazio(DependencyObject element)
        => (bool)element.GetValue(PermiteVazioProperty);

    public static void SetPermiteVazio(DependencyObject element, bool value)
        => element.SetValue(PermiteVazioProperty, value);

    public static void InserirDigito(TextBox box, char digito)
    {
        if (box.IsReadOnly || !char.IsDigit(digito))
            return;

        Escrever(box, MascaraMonetaria.AcrescentarDigito(box.Text, digito, SelecaoInteira(box)));
    }

    public static void Apagar(TextBox box)
    {
        if (box.IsReadOnly)
            return;

        Escrever(box, MascaraMonetaria.Apagar(box.Text, SelecaoInteira(box), GetPermiteVazio(box)));
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        if (e.NewValue is true)
        {
            textBox.TextAlignment = TextAlignment.Right;
            textBox.PreviewTextInput += OnPreviewTextInput;
            textBox.PreviewKeyDown += OnPreviewKeyDown;
            textBox.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
            textBox.GotKeyboardFocus += OnGotKeyboardFocus;
            DataObject.AddPastingHandler(textBox, OnPaste);
        }
        else
        {
            textBox.PreviewTextInput -= OnPreviewTextInput;
            textBox.PreviewKeyDown -= OnPreviewKeyDown;
            textBox.PreviewMouseLeftButtonUp -= OnPreviewMouseLeftButtonUp;
            textBox.GotKeyboardFocus -= OnGotKeyboardFocus;
            DataObject.RemovePastingHandler(textBox, OnPaste);
        }
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox box || box.IsReadOnly)
            return;

        e.Handled = true;
        var texto = box.Text;
        var substituir = SelecaoInteira(box);
        var mudou = false;
        foreach (var caractere in e.Text)
        {
            if (!char.IsDigit(caractere))
                continue;

            texto = MascaraMonetaria.AcrescentarDigito(texto, caractere, substituir);
            substituir = false;
            mudou = true;
        }

        if (mudou)
            Escrever(box, texto ?? string.Empty);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.IsReadOnly)
            return;

        if (e.Key is not (Key.Back or Key.Delete))
            return;

        e.Handled = true;
        Apagar(box);
    }

    private static void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox box || box.IsReadOnly)
            return;

        // O clique posiciona o cursor depois deste evento. A seleção inteira precisa vir em seguida,
        // para o primeiro dígito substituir o valor que já estava no campo.
        box.Dispatcher.BeginInvoke(() =>
        {
            if (box.IsKeyboardFocused)
                box.SelectAll();
        }, DispatcherPriority.Input);
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box)
            return;

        box.SelectAll();
        box.Dispatcher.BeginInvoke(() =>
        {
            if (box.IsKeyboardFocused)
                box.SelectAll();
        }, DispatcherPriority.Input);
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
        var texto = MascaraMonetaria.Colar(colado, GetPermiteVazio(box));
        if (texto is not null)
            Escrever(box, texto);
    }

    private static bool SelecaoInteira(TextBox box)
    {
        var tamanho = box.Text?.Length ?? 0;
        return tamanho == 0 || (box.SelectionStart == 0 && box.SelectionLength == tamanho);
    }

    private static void Escrever(TextBox box, string texto)
    {
        var cursor = texto.Length;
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
