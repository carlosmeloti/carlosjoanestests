namespace AcaiPos.Management.Imagens;

public static class ImagemLogo
{
    private static string? _gravada;
    private static ImageSource? _gravadaFonte;

    public static ImageSource? Exibida() => _gravadaFonte;

    public static ImageSource? DeBase64(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var bytes = Convert.FromBase64String(texto);
        return ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    /// <summary>
    /// Guarda a logo da sessão e devolve a mesma fonte enquanto o conteúdo não muda.
    /// Sem texto, não há imagem.
    /// </summary>
    public static ImageSource? Guardar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            _gravada = null;
            _gravadaFonte = null;
            return null;
        }

        if (_gravadaFonte is not null && _gravada == texto)
            return _gravadaFonte;

        _gravada = texto;
        var bytes = Convert.FromBase64String(texto);
        _gravadaFonte = ImageSource.FromStream(() => new MemoryStream(bytes));
        return _gravadaFonte;
    }

    public static void Limpar()
    {
        _gravada = null;
        _gravadaFonte = null;
    }
}
