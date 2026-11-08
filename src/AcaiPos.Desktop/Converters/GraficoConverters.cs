using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AcaiPos.Desktop.Controls;

namespace AcaiPos.Desktop.Converters;

public sealed class IndiceCorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var indice = value is int n ? n : 0;
        var cor = GraficoDesempenho.Cor(indice);
        var pincel = new SolidColorBrush(cor);
        pincel.Freeze();
        return pincel;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ParticipacaoGridLengthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var parte = value is double numero ? Math.Clamp(numero, 0, 1) : 0;
        var livre = parameter as string == "livre";
        return new GridLength(Math.Max(0, livre ? 1 - parte : parte), GridUnitType.Star);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
