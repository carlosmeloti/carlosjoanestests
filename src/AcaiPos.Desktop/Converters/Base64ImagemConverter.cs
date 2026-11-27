using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AcaiPos.Desktop.Converters;

/// <summary>
/// Monta a imagem do bloco a partir do base64 da foto marcada. Sem conteúdo, devolve nulo e o bloco não reserva quadro.
/// </summary>
public sealed class Base64ImagemConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Criar(value as string, 320);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    public static ImageSource? Criar(string? texto, int largura)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        try
        {
            var bytes = System.Convert.FromBase64String(texto);
            using var fluxo = new MemoryStream(bytes);
            var imagem = new BitmapImage();
            imagem.BeginInit();
            imagem.CacheOption = BitmapCacheOption.OnLoad;
            imagem.DecodePixelWidth = largura;
            imagem.StreamSource = fluxo;
            imagem.EndInit();
            imagem.Freeze();
            return imagem;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
