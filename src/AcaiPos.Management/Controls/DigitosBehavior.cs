namespace AcaiPos.Management.Controls;

public class DigitosBehavior : Behavior<Entry>
{
    protected override void OnAttachedTo(Entry bindable)
    {
        base.OnAttachedTo(bindable);
        bindable.TextChanged += AoMudar;
    }

    protected override void OnDetachingFrom(Entry bindable)
    {
        bindable.TextChanged -= AoMudar;
        base.OnDetachingFrom(bindable);
    }

    private static void AoMudar(object? sender, TextChangedEventArgs e)
    {
        if (sender is not Entry campo || e.NewTextValue is null)
            return;
        var digitos = new string(e.NewTextValue.Where(char.IsDigit).ToArray());
        if (digitos == e.NewTextValue)
            return;
        campo.Text = digitos;
    }
}
