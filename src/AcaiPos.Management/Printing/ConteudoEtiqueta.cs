namespace AcaiPos.Management.Printing;

public sealed class ConteudoEtiqueta
{
    public string Nome { get; init; } = string.Empty;
    public decimal Preco { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string? CodigoBarras { get; init; }
    public string Unidade { get; init; } = "UN";
    public string NomeLoja { get; init; } = string.Empty;
    public byte[]? Logo { get; init; }
}
