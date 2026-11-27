using AcaiPos.Domain.Common;
using AcaiPos.Domain.Fiscal;

namespace AcaiPos.Domain.Entities;

public sealed class Fornecedor : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Cnpj { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;
    public string? Fantasia { get; private set; }
    public string? InscricaoEstadual { get; private set; }
    public string? Endereco { get; private set; }
    public string? Bairro { get; private set; }
    public string? Municipio { get; private set; }
    public string? Uf { get; private set; }
    public string? Cep { get; private set; }
    public string? Telefone { get; private set; }

    private Fornecedor()
    {
    }

    public static Fornecedor Criar(
        Guid empresaId,
        string cnpj,
        string nome,
        string? fantasia,
        string? inscricaoEstadual,
        string? logradouro,
        string? numero,
        string? bairro,
        string? municipio,
        string? uf,
        string? cep,
        string? telefone)
    {
        var digitos = AcaiPos.Domain.Fiscal.Cnpj.Normalizar(cnpj);
        if (empresaId == Guid.Empty || digitos is null || !AcaiPos.Domain.Fiscal.Cnpj.Valido(digitos))
            throw new DomainException("CNPJ do emitente é inválido.");
        var nomeLimpo = (nome ?? string.Empty).Trim();
        if (nomeLimpo.Length < 3)
            throw new DomainException("Nome do emitente deve ter ao menos 3 caracteres.");

        var endereco = string.Join(", ", new[] { logradouro, numero }.Where(parte => !string.IsNullOrWhiteSpace(parte)));
        return new Fornecedor
        {
            EmpresaId = empresaId,
            Cnpj = digitos,
            Nome = Cortar(nomeLimpo, 120),
            Fantasia = CortarOpcional(fantasia, 120),
            InscricaoEstadual = CortarOpcional(inscricaoEstadual, 20),
            Endereco = CortarOpcional(endereco, 160),
            Bairro = CortarOpcional(bairro, 80),
            Municipio = CortarOpcional(municipio, 80),
            Uf = CortarOpcional(uf, 2)?.ToUpperInvariant(),
            Cep = DigitosOpcional(cep, 8),
            Telefone = DigitosOpcional(telefone, 14)
        };
    }

    public void Atualizar(
        string nome,
        string? fantasia,
        string? inscricaoEstadual,
        string? endereco,
        string? bairro,
        string? municipio,
        string? uf,
        string? cep,
        string? telefone)
    {
        var nomeLimpo = (nome ?? string.Empty).Trim();
        if (nomeLimpo.Length < 3)
            throw new DomainException("Nome do emitente deve ter ao menos 3 caracteres.");

        Nome = Cortar(nomeLimpo, 120);
        Fantasia = CortarOpcional(fantasia, 120);
        InscricaoEstadual = CortarOpcional(inscricaoEstadual, 20);
        Endereco = CortarOpcional(endereco, 160);
        Bairro = CortarOpcional(bairro, 80);
        Municipio = CortarOpcional(municipio, 80);
        Uf = CortarOpcional(uf, 2)?.ToUpperInvariant();
        Cep = DigitosOpcional(cep, 8);
        Telefone = DigitosOpcional(telefone, 14);
    }

    private static string Cortar(string texto, int limite)
        => texto.Length <= limite ? texto : texto[..limite];

    private static string? CortarOpcional(string? texto, int limite)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        var limpo = texto.Trim();
        return limpo.Length <= limite ? limpo : limpo[..limite];
    }

    private static string? DigitosOpcional(string? texto, int limite)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        var digitos = new string(texto.Where(char.IsDigit).ToArray());
        if (digitos.Length == 0)
            return null;
        return digitos.Length <= limite ? digitos : digitos[..limite];
    }
}
