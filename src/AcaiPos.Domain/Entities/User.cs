using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class User : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public string PinHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool PedidosEmBlocos { get; private set; }
    public string? Permissoes { get; private set; }

    private User()
    {
    }

    public static User Create(string name, string username, string pinHash, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome do usuário é obrigatório.");
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException("Login é obrigatório.");
        if (string.IsNullOrWhiteSpace(pinHash))
            throw new DomainException("PIN é obrigatório.");

        return new User
        {
            Name = name.Trim(),
            Username = username.Trim().ToLowerInvariant(),
            PinHash = pinHash,
            Role = role,
            IsActive = true
        };
    }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated();
    }

    public void Activate()
    {
        IsActive = true;
        MarkUpdated();
    }

    public void UpdatePin(string pinHash)
    {
        if (string.IsNullOrWhiteSpace(pinHash))
            throw new DomainException("PIN é obrigatório.");

        PinHash = pinHash;
        MarkUpdated();
    }

    public void Update(string name, UserRole role, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome do usuário é obrigatório.");

        Name = name.Trim();
        Role = role;
        IsActive = isActive;
        Permissoes = null;
        MarkUpdated();
    }

    public void Renomear(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException("Login é obrigatório.");

        Username = username.Trim().ToLowerInvariant();
        MarkUpdated();
    }

    public void DefinirPedidosEmBlocos(bool blocos) => PedidosEmBlocos = blocos;

    public void DeslocarLogin()
    {
        Username = "~" + Guid.NewGuid().ToString("N");
        MarkUpdated();
    }

    public void AplicarDescida(
        string name,
        string username,
        string pinHash,
        UserRole role,
        IReadOnlyList<string>? permissoes,
        bool isActive,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome do usuário é obrigatório.");
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException("Login é obrigatório.");
        if (string.IsNullOrWhiteSpace(pinHash))
            throw new DomainException("PIN é obrigatório.");

        Name = name.Trim();
        Username = username.Trim().ToLowerInvariant();
        PinHash = pinHash;
        Role = role;
        IsActive = isActive;
        Permissoes = permissoes is null || permissoes.Count == 0
            ? null
            : string.Join(' ', permissoes);
        AplicarTrilhaCentral(updatedAt, deletedAt);
    }

    public bool TemPermissao(string codigo)
    {
        if (string.IsNullOrWhiteSpace(Permissoes))
            return PermissoesDoPapel.Concede(Role, codigo);

        return Permissoes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(codigo, StringComparer.Ordinal);
    }

    public bool CanCancelSales => TemPermissao(Permissao.VendaCancelar);
    public bool CanApplyDiscount => TemPermissao(Permissao.VendaDesconto);
    public bool CanChangeItemPrice => TemPermissao(Permissao.VendaPrecoItem);
    public bool CanDiscountItem => TemPermissao(Permissao.VendaDescontoItem);
    public bool CanManageProducts => TemPermissao(Permissao.CatalogoGerir);
    public bool CanManageUsers => TemPermissao(Permissao.UsuariosGerir);
    public bool CanOpenCashRegister => IsActive;
}
