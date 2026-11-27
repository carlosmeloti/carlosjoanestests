using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AcaiPos.Desktop.Converters;

/// <summary>
/// Liga a faixa da foto à marcação. Sem foto a faixa some e o texto ocupa o bloco.
/// </summary>
public sealed class FaixaDoBlocoConverter : IValueConverter
{
    public double ComFoto { get; set; } = 1;

    public double SemFoto { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var estrela = value is true ? ComFoto : SemFoto;
        if (estrela <= 0)
            return new GridLength(0);

        return new GridLength(estrela, GridUnitType.Star);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
