using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public class Cliente : AuditableEntity
{
    public string Nome { get; private set; } = string.Empty;
    public string? Documento { get; private set; }
    public string? Telefone { get; private set; }
    public string? TelefoneSecundario { get; private set; }
    public byte[]? Foto { get; private set; }

    private Cliente()
    {
    }

    public static Cliente Criar(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto)
    {
        var pessoa = new Cliente();
        pessoa.Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        return pessoa;
    }

    public void Atualizar(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        MarkUpdated();
    }

    public void AplicarCentral(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        AplicarTrilhaCentral(updatedAt, deletedAt);
    }

    private void Atribuir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
        => PessoaRegras.Atribuir(nome, documento, telefone, telefoneSecundario, foto, Definir);

    private void Definir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Nome = nome;
        Documento = documento;
        Telefone = telefone;
        TelefoneSecundario = telefoneSecundario;
        Foto = foto;
    }
}

public class Vendedor : AuditableEntity
{
    public string Nome { get; private set; } = string.Empty;
    public string? Documento { get; private set; }
    public string? Telefone { get; private set; }
    public string? TelefoneSecundario { get; private set; }
    public byte[]? Foto { get; private set; }

    private Vendedor()
    {
    }

    public static Vendedor Criar(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto)
    {
        var pessoa = new Vendedor();
        pessoa.Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        return pessoa;
    }

    public void Atualizar(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        MarkUpdated();
    }

    public void AplicarCentral(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        AplicarTrilhaCentral(updatedAt, deletedAt);
    }

    private void Atribuir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
        => PessoaRegras.Atribuir(nome, documento, telefone, telefoneSecundario, foto, Definir);

    private void Definir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Nome = nome;
        Documento = documento;
        Telefone = telefone;
        TelefoneSecundario = telefoneSecundario;
        Foto = foto;
    }
}

public static class PessoaRegras
{
    public const int FotoMaxima = 256 * 1024;

    public static void Atribuir(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        Action<string, string?, string?, string?, byte[]?> definir)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome é obrigatório.");
        if (nome.Trim().Length > 120)
            throw new DomainException("Nome deve ter no máximo 120 caracteres.");
        if (foto is { Length: > FotoMaxima })
            throw new DomainException("A foto deve ter no máximo 256 KB.");

        definir(
            nome.Trim(),
            Documento(documento),
            Telefone(telefone),
            Telefone(telefoneSecundario),
            foto is { Length: > 0 } ? foto : null);
    }

    public static string? Documento(string? texto)
    {
        var digitos = Digitos(texto);
        if (digitos.Length == 0)
            return null;
        if (digitos.Length is not (11 or 14))
            throw new DomainException("Documento deve ter 11 ou 14 dígitos.");
        return digitos;
    }

    public static string? Telefone(string? texto)
    {
        var digitos = Digitos(texto);
        if (digitos.Length == 0)
            return null;
        if (digitos.Length > 15)
            throw new DomainException("Telefone deve ter no máximo 15 dígitos.");
        return digitos;
    }

    public static string Digitos(string? texto)
        => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());
}
