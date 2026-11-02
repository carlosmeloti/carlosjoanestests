using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Autorizacao;

public static class Permissao
{
    public const string VendaDesconto = "venda.desconto";
    public const string VendaCancelar = "venda.cancelar";
    public const string CatalogoGerir = "catalogo.gerir";
    public const string UsuariosGerir = "usuarios.gerir";
    public const string GestaoEntrar = "gestao.entrar";
}

public static class PermissoesDoPapel
{
    public static IReadOnlyList<string> De(UserRole papel) => papel switch
    {
        UserRole.Administrator =>
        [
            Permissao.VendaDesconto,
            Permissao.VendaCancelar,
            Permissao.CatalogoGerir,
            Permissao.UsuariosGerir,
            Permissao.GestaoEntrar
        ],
        UserRole.Manager =>
        [
            Permissao.VendaDesconto,
            Permissao.VendaCancelar,
            Permissao.CatalogoGerir,
            Permissao.GestaoEntrar
        ],
        _ => []
    };

    public static bool Concede(UserRole papel, string codigo)
        => De(papel).Contains(codigo, StringComparer.Ordinal);

    public static string Texto(UserRole papel) => string.Join(' ', De(papel));
}
