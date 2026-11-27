using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;

namespace AcaiPos.Desktop.Imagens;

/// <summary>
/// Reduz a foto antes do base64: lado maior em 800 px e JPEG até o teto aceito pelo banco e pelo ciclo.
/// A ficha de cliente usa o mesmo JPEG até o teto de 256 KB.
/// </summary>
public static class RedutorDeImagem
{
    public static byte[] CaberNaFicha(byte[] bytes)
    {
        if (bytes.Length == 0)
            throw new DomainException("Não foi possível ler a imagem.");
        if (bytes.Length <= PessoaRegras.FotoMaxima)
            return bytes;

        var origem = Ler(bytes);
        var maior = Math.Max(origem.PixelWidth, origem.PixelHeight);
        var lado = Math.Min(maior, ProductImage.LadoMaximo);
        while (true)
        {
            var quadro = Lado(origem, lado);
            for (var qualidade = 80; qualidade >= 35; qualidade -= 5)
            {
                var encoder = new JpegBitmapEncoder { QualityLevel = qualidade };
                encoder.Frames.Add(BitmapFrame.Create(quadro));
                using var saida = new MemoryStream();
                encoder.Save(saida);
                if (saida.Length <= PessoaRegras.FotoMaxima)
                    return saida.ToArray();
            }

            if (lado <= 160)
                break;

            var proximo = (int)(lado * 0.8);
            lado = proximo < 160 ? 160 : proximo;
        }

        throw new DomainException("A foto deve ter no máximo 256 KB.");
    }

    public static string ParaJpeg(string caminho)
    {
        if (!File.Exists(caminho))
            throw new DomainException("Imagem não encontrada.");

        var origem = Ler(File.ReadAllBytes(caminho));
        origem = Lado(origem, ProductImage.LadoMaximo);

        for (var qualidade = 80; qualidade >= 35; qualidade -= 5)
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = qualidade };
            encoder.Frames.Add(BitmapFrame.Create(origem));
            using var saida = new MemoryStream();
            encoder.Save(saida);
            var texto = Convert.ToBase64String(saida.ToArray());
            if (texto.Length <= ProductImage.TetoBase64)
                return texto;
        }

        throw new DomainException("A imagem continua grande demais depois da redução.");
    }

    private static BitmapSource Ler(byte[] bytes)
    {
        try
        {
            using var fluxo = new MemoryStream(bytes);
            var decoder = BitmapDecoder.Create(fluxo, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
                throw new DomainException("Não foi possível ler a imagem.");

            var convertido = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Bgra32, null, 0);
            var origem = new CachedBitmap(convertido, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            origem.Freeze();
            return origem;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidOperationException or OutOfMemoryException)
        {
            throw new DomainException("Não foi possível ler a imagem.");
        }
    }

    private static BitmapSource Lado(BitmapSource origem, int lado)
    {
        var maior = Math.Max(origem.PixelWidth, origem.PixelHeight);
        if (maior <= lado)
            return origem;

        var transformacao = new ScaleTransform(lado / (double)maior, lado / (double)maior);
        transformacao.Freeze();
        var reduzida = new TransformedBitmap(origem, transformacao);
        reduzida.Freeze();
        return reduzida;
    }
}
