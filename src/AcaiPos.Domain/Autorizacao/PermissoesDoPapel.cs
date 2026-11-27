using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Autorizacao;

public static class Permissao
{
    public const string VendaDesconto = "venda.desconto";
    public const string VendaPrecoItem = "venda.preco.item";
    public const string VendaDescontoItem = "venda.desconto.item";
    public const string VendaCancelar = "venda.cancelar";
    public const string CatalogoGerir = "catalogo.gerir";
    public const string UsuariosGerir = "usuarios.gerir";
    public const string GestaoEntrar = "gestao.entrar";
    public const string FidelidadeConsultar = "fidelidade.consultar";
    public const string FidelidadeGerir = "fidelidade.gerir";
}

public static class PermissoesDoPapel
{
    public static IReadOnlyList<string> De(UserRole papel) => papel switch
    {
        UserRole.Administrator =>
        [
            Permissao.VendaDesconto,
            Permissao.VendaPrecoItem,
            Permissao.VendaDescontoItem,
            Permissao.VendaCancelar,
            Permissao.CatalogoGerir,
            Permissao.UsuariosGerir,
            Permissao.GestaoEntrar,
            Permissao.FidelidadeConsultar,
            Permissao.FidelidadeGerir
        ],
        UserRole.Manager =>
        [
            Permissao.VendaDesconto,
            Permissao.VendaPrecoItem,
            Permissao.VendaDescontoItem,
            Permissao.VendaCancelar,
            Permissao.CatalogoGerir,
            Permissao.GestaoEntrar,
            Permissao.FidelidadeConsultar
        ],
        UserRole.AdvancedOperator =>
        [
            Permissao.VendaPrecoItem,
            Permissao.VendaDescontoItem
        ],
        _ => []
    };

    public static bool Concede(UserRole papel, string codigo)
        => De(papel).Contains(codigo, StringComparer.Ordinal);

    public static string Texto(UserRole papel) => string.Join(' ', De(papel));
}
