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
    public decimal Comissao { get; set; }
    public List<EnderecoPedido>? Enderecos { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class EnderecoPedido
{
    public Guid Id { get; set; }
    public string? Apelido { get; set; }
    public string Logradouro { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string? Complemento { get; set; }
    public string Bairro { get; set; } = string.Empty;
    public string Cidade { get; set; } = string.Empty;
    public string Uf { get; set; } = string.Empty;
    public string Cep { get; set; } = string.Empty;
    public string? Ibge { get; set; }
    public bool Entrega { get; set; }
}

public sealed class PessoasRemotas
{
    public List<PessoaPedido> Pessoas { get; set; } = [];
}
