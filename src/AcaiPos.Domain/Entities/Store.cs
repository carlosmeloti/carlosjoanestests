using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public class Store : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public string? Logo { get; private set; }
    public int EanPadrao { get; private set; } = 13;

    private Store()
    {
    }

    public static Store Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Código da loja é obrigatório.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome da loja é obrigatório.");

        return new Store
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            IsActive = true
        };
    }

    public void DefinirLogo(string? logo)
    {
        if (string.IsNullOrWhiteSpace(logo))
        {
            Logo = null;
            MarkUpdated();
            return;
        }

        var texto = logo.Trim();
        if (texto.Length > ProductImage.TetoBase64)
            throw new DomainException("A imagem continua grande demais depois da redução.");

        try
        {
            Convert.FromBase64String(texto);
        }
        catch (FormatException)
        {
            throw new DomainException("Não foi possível ler a imagem.");
        }

        Logo = texto;
        MarkUpdated();
    }

    public void DefinirEanPadrao(int tipo)
    {
        if (tipo is not (8 or 13))
            throw new DomainException("O EAN padrão deve ser 8 ou 13.");

        EanPadrao = tipo;
        MarkUpdated();
    }
}
