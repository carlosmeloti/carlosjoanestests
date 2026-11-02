using AcaiPos.Domain.Enums;

namespace AcaiPos.Api.Dtos;

public sealed record UsuarioInicialRequest(Guid LojaId, string Nome, string Username, string Senha, string Pin);

public sealed record SessaoPedido(string Username, string Senha);

public sealed record SessaoResponse(
    string AccessToken,
    int ExpiresIn,
    string Nome,
    string Username,
    Guid LojaId,
    string Papel,
    IReadOnlyList<string> Permissoes);

public sealed class UsuarioPedido
{
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public UserRole Papel { get; set; }
    public string? Pin { get; set; }
    public string? Senha { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UsuarioGestaoItem
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public UserRole Papel { get; set; }
    public bool IsActive { get; set; }
    public List<string> Permissoes { get; set; } = [];
}

public sealed class UsuariosGestao
{
    public List<UsuarioGestaoItem> Usuarios { get; set; } = [];
}

public sealed class UsuarioDescida
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PinHash { get; set; } = string.Empty;
    public UserRole Papel { get; set; }
    public List<string> Permissoes { get; set; } = [];
    public bool IsActive { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class UsuariosDescida
{
    public List<UsuarioDescida> Usuarios { get; set; } = [];
}
