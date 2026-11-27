using AcaiPos.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public readonly record struct ConsultaNormalizada(int Pagina, int Tamanho, string? Termo, string Campo);

public static class ConsultaPagina
{
    public const int TamanhoPadrao = 20;
    public const int TamanhoMaximo = 100;

    public static ConsultaNormalizada Normalizar(int pagina, int tamanho, string? termo, string? campo)
    {
        var paginaOk = pagina < 1 ? 1 : pagina;
        var tamanhoOk = tamanho < 1 ? TamanhoPadrao : Math.Min(tamanho, TamanhoMaximo);
        var termoOk = string.IsNullOrWhiteSpace(termo) ? null : termo.Trim();
        var campoOk = (campo ?? string.Empty).Trim().ToLowerInvariant();
        if (campoOk is not ("id" or "nome" or "documento" or "produto" or "sku" or "codigo"))
            campoOk = termoOk is null ? string.Empty : "nome";
        return new ConsultaNormalizada(paginaOk, tamanhoOk, termoOk, campoOk);
    }

    public static string Contem(string termo) => "%" + termo + "%";

    public static async Task<PaginaGestao<T>> MaterializarAsync<T>(
        IQueryable<T> consulta,
        int pagina,
        int tamanho,
        CancellationToken cancellationToken)
    {
        var total = await consulta.CountAsync(cancellationToken);
        var ultima = total == 0 ? 1 : (int)Math.Ceiling(total / (double)tamanho);
        var paginaOk = Math.Min(Math.Max(pagina, 1), ultima);
        var itens = total == 0
            ? []
            : await consulta.Skip((paginaOk - 1) * tamanho).Take(tamanho).ToListAsync(cancellationToken);
        return new PaginaGestao<T>
        {
            Itens = itens,
            Pagina = paginaOk,
            Tamanho = tamanho,
            Total = total
        };
    }
}
