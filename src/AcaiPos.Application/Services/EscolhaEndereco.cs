namespace AcaiPos.Application.Services;

public static class EscolhaEndereco
{
    public static T? ParaPedido<T>(IReadOnlyList<T> enderecos, Func<T, bool> entrega, Func<T, string?> tipo)
        where T : class
    {
        if (enderecos.Count == 0)
            return null;
        if (enderecos.Count == 1)
            return enderecos[0];

        T? marcado = null;
        foreach (var endereco in enderecos)
        {
            if (!entrega(endereco))
                continue;
            marcado = endereco;
            break;
        }

        var casa = PorTipo(enderecos, tipo, "Casa");
        var trabalho = PorTipo(enderecos, tipo, "Trabalho");
        if (casa is null)
            return trabalho ?? marcado;
        return marcado ?? casa;
    }

    private static T? PorTipo<T>(IReadOnlyList<T> enderecos, Func<T, string?> tipo, string nome)
        where T : class
    {
        foreach (var endereco in enderecos)
        {
            if (string.Equals(tipo(endereco)?.Trim(), nome, StringComparison.OrdinalIgnoreCase))
                return endereco;
        }

        return null;
    }
}
