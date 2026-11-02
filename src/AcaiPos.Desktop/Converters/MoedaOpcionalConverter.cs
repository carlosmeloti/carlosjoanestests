using System.Globalization;
using System.Windows.Data;
using AcaiPos.Application.Formatting;

namespace AcaiPos.Desktop.Converters;

/// <summary>
/// Converte um decimal opcional para texto em reais. Vazio significa sem valor.
/// </summary>
public sealed class MoedaOpcionalConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null)
            return string.Empty;

        if (value is decimal valor)
            return MascaraMonetaria.Formatar(valor);

        return string.Empty;
    }

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var texto = value as string;
        if (string.IsNullOrWhiteSpace(texto))
            return Nullable.GetUnderlyingType(targetType) is null ? 0m : null;

        return MascaraMonetaria.TentarInterpretar(texto, out var valor)
            ? valor
            : Binding.DoNothing;
    }
}
