namespace AcaiPos.Api.Dtos;

public sealed class PessoaPedido
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefone { get; set; }
    public string? TelefoneSecundario { get; set; }
    public byte[]? Foto { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class PessoasRemotas
{
    public List<PessoaPedido> Pessoas { get; set; } = [];
}
