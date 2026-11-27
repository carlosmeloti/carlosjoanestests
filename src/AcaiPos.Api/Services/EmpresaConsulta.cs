using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public static class EmpresaConsulta
{
    public static async Task<Guid> DaLojaAsync(CentralDbContext db, Guid lojaId, CancellationToken cancellationToken)
    {
        if (lojaId == Guid.Empty)
            throw new RecusaApiException("Loja do cadastro é obrigatória.");

        var loja = await db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new RecusaApiException("Loja não encontrada.");
        var empresaId = db.Entry(loja).Property<Guid>("EmpresaId").CurrentValue;
        if (empresaId == Guid.Empty)
            throw new RecusaApiException("Loja sem empresa.");
        return empresaId;
    }
}

public static class CatalogoPosicao
{
    public static async Task GravarAsync(
        CentralDbContext db,
        Guid produtoId,
        Guid lojaId,
        decimal salePrice,
        decimal? costPrice,
        decimal estoque,
        DateTime quando,
        bool espalharPreco,
        CancellationToken cancellationToken)
    {
        await DefinirPrecoAsync(db, produtoId, lojaId, salePrice, costPrice, quando, forcar: true, cancellationToken);
        await DefinirSaldoAsync(db, produtoId, lojaId, estoque, quando, cancellationToken);
        if (!espalharPreco)
            return;

        var lojas = await db.Stores
            .Where(item => item.Id != lojaId && item.DeletedAt == null)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        foreach (var outra in lojas)
            await GarantirInicialAsync(db, produtoId, outra, salePrice, costPrice, quando, cancellationToken);
    }

    public static async Task GravarPrecoAsync(
        CentralDbContext db,
        Guid produtoId,
        Guid lojaId,
        decimal salePrice,
        decimal? costPrice,
        DateTime quando,
        bool espalharInicial,
        CancellationToken cancellationToken)
    {
        await DefinirPrecoAsync(db, produtoId, lojaId, salePrice, costPrice, quando, forcar: true, cancellationToken);
        if (!espalharInicial)
            return;

        if (!await db.SaldosLoja.AnyAsync(item => item.ProductId == produtoId && item.LojaId == lojaId, cancellationToken))
            db.SaldosLoja.Add(SaldoLoja.Criar(produtoId, lojaId, 0, quando));

        var lojas = await db.Stores
            .Where(item => item.Id != lojaId && item.DeletedAt == null)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        foreach (var outra in lojas)
            await GarantirInicialAsync(db, produtoId, outra, salePrice, costPrice, quando, cancellationToken);
    }

    public static async Task<PrecoLoja> DefinirPrecoAsync(
        CentralDbContext db,
        Guid produtoId,
        Guid lojaId,
        decimal salePrice,
        decimal? costPrice,
        DateTime quando,
        bool forcar,
        CancellationToken cancellationToken)
    {
        var atual = await db.PrecosLoja.FirstOrDefaultAsync(
            item => item.ProductId == produtoId && item.LojaId == lojaId,
            cancellationToken);
        if (atual is null)
        {
            atual = PrecoLoja.Criar(produtoId, lojaId, salePrice, costPrice, quando);
            db.PrecosLoja.Add(atual);
            return atual;
        }

        if (!forcar && quando <= atual.UpdatedAt)
            return atual;

        atual.Definir(salePrice, costPrice, quando);
        return atual;
    }

    public static async Task DefinirSaldoAsync(
        CentralDbContext db,
        Guid produtoId,
        Guid lojaId,
        decimal quantidade,
        DateTime quando,
        CancellationToken cancellationToken)
    {
        var atual = await db.SaldosLoja.FirstOrDefaultAsync(
            item => item.ProductId == produtoId && item.LojaId == lojaId,
            cancellationToken);
        if (atual is null)
        {
            db.SaldosLoja.Add(SaldoLoja.Criar(produtoId, lojaId, quantidade, quando));
            return;
        }

        atual.Definir(quantidade, quando);
    }

    public static async Task CopiarParaLojaNovaAsync(CentralDbContext db, Guid lojaId, CancellationToken cancellationToken)
    {
        var produtos = await db.Products
            .Where(item => item.DeletedAt == null)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        foreach (var produtoId in produtos)
        {
            if (await db.PrecosLoja.AnyAsync(item => item.ProductId == produtoId && item.LojaId == lojaId, cancellationToken))
                continue;

            var origem = await db.PrecosLoja
                .Where(item => item.ProductId == produtoId)
                .OrderBy(item => item.UpdatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (origem is null)
                continue;

            await GarantirInicialAsync(db, produtoId, lojaId, origem.SalePrice, origem.CostPrice, origem.UpdatedAt, cancellationToken);
        }
    }

    private static async Task GarantirInicialAsync(
        CentralDbContext db,
        Guid produtoId,
        Guid lojaId,
        decimal salePrice,
        decimal? costPrice,
        DateTime quando,
        CancellationToken cancellationToken)
    {
        if (!await db.PrecosLoja.AnyAsync(item => item.ProductId == produtoId && item.LojaId == lojaId, cancellationToken))
            db.PrecosLoja.Add(PrecoLoja.Criar(produtoId, lojaId, salePrice, costPrice, quando));
        if (!await db.SaldosLoja.AnyAsync(item => item.ProductId == produtoId && item.LojaId == lojaId, cancellationToken))
            db.SaldosLoja.Add(SaldoLoja.Criar(produtoId, lojaId, 0, quando));
    }
}
