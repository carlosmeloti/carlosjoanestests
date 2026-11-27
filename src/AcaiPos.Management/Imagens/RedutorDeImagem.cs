using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace AcaiPos.Management.Imagens;

/// <summary>
/// Mesmo teto das fotos de produto: lado maior em 800 px e JPEG até 200 mil caracteres em base64.
/// </summary>
public static class RedutorDeImagem
{
    public const int LadoMaximo = 800;
    public const int TetoBase64 = 200_000;

    public static async Task<string> ParaJpegAsync(Stream origem)
    {
        using var copia = new MemoryStream();
        await origem.CopyToAsync(copia);
        if (copia.Length == 0)
            throw new InvalidOperationException("Não foi possível ler a imagem.");

        copia.Position = 0;
        using var entrada = copia.AsRandomAccessStream();
        BitmapDecoder decoder;
        try
        {
            decoder = await BitmapDecoder.CreateAsync(entrada);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("Não foi possível ler a imagem.");
        }

        var maior = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
        var escala = Math.Min(1d, LadoMaximo / (double)maior);
        var largura = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * escala));
        var altura = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * escala));
        var pixels = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            new BitmapTransform
            {
                ScaledWidth = largura,
                ScaledHeight = altura,
                InterpolationMode = BitmapInterpolationMode.Fant
            },
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
        var dados = pixels.DetachPixelData();

        for (var qualidade = 0.8; qualidade >= 0.35; qualidade -= 0.05)
        {
            var texto = await CodificarAsync(dados, largura, altura, decoder.DpiX, decoder.DpiY, qualidade);
            if (texto.Length <= TetoBase64)
                return texto;
        }

        throw new InvalidOperationException("A imagem continua grande demais depois da redução.");
    }

    private static async Task<string> CodificarAsync(
        byte[] dados,
        uint largura,
        uint altura,
        double dpiX,
        double dpiY,
        double qualidade)
    {
        using var saida = new InMemoryRandomAccessStream();
        var propriedades = new BitmapPropertySet
        {
            ["ImageQuality"] = new BitmapTypedValue(qualidade, Windows.Foundation.PropertyType.Single)
        };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, saida, propriedades);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, largura, altura, dpiX, dpiY, dados);
        await encoder.FlushAsync();
        saida.Seek(0);
        using var leitura = saida.AsStreamForRead();
        using var memoria = new MemoryStream();
        await leitura.CopyToAsync(memoria);
        return Convert.ToBase64String(memoria.ToArray());
    }
}
