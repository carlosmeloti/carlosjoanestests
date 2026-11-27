using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class CatalogoService : ICatalogoService
{
    private readonly CentralDbContext _db;

    public CatalogoService(CentralDbContext db) => _db = db;

    public async Task<CategoriaCatalogo> UpsertCategoriaAsync(CategoriaCatalogo pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, pedido.LojaId, cancellationToken);
        ExigirId(pedido.Id);
        var atual = await CategoriaAsync(empresaId, pedido.Id, cancellationToken);
        var quando = pedido.UpdatedAt ?? DateTime.UtcNow;
        if (atual is null)
        {
            atual = Category.Create(pedido.Name, pedido.Description, pedido.SortOrder);
            atual.AdotarId(pedido.Id);
            _db.Add(atual);
        }

        if (!pedido.IsActive || pedido.DeletedAt is not null)
            atual.Update(pedido.Name, pedido.Description, pedido.SortOrder, false);
        else
            atual.Update(pedido.Name, pedido.Description, pedido.SortOrder, true);
        atual.DefinirPadrao(pedido.IsDefault);
        atual.AplicarTrilhaCentral(quando, pedido.DeletedAt);
        MarcarEmpresa(atual, empresaId);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(atual, pedido.LojaId);
    }

    public async Task<ProdutoCatalogo> UpsertProdutoAsync(ProdutoCatalogo pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, pedido.LojaId, cancellationToken);
        ExigirId(pedido.Id);
        await ExigirCategoriasAsync(empresaId, pedido.CategoryIds, cancellationToken);
        var quando = pedido.UpdatedAt ?? DateTime.UtcNow;
        var atual = await ProdutoAsync(empresaId, pedido.Id, cancellationToken);
        if (atual is null)
        {
            atual = Product.Create(
                pedido.Name,
                pedido.Sku,
                pedido.CategoryIds,
                pedido.SalePrice,
                pedido.Barcode,
                pedido.CostPrice,
                pedido.StockQuantity,
                pedido.UnitOfMeasure,
                pedido.Ncm,
                pedido.Cfop,
                pedido.Origem,
                pedido.Csosn,
                pedido.Cest,
                pedido.PisCst,
                pedido.CofinsCst,
                pedido.IbsCbsCst,
                pedido.CClassTrib,
                pedido.IcmsCst,
                pedido.AliquotaIcms);
            atual.AdotarId(pedido.Id);
            atual.RedefinirCategorias(pedido.CategoryIds);
            if (!pedido.IsActive)
                atual.Update(atual.Name, atual.Sku, pedido.CategoryIds, atual.SalePrice, atual.Barcode, atual.CostPrice, atual.UnitOfMeasure, false);
            _db.Add(atual);
        }
        else
        {
            atual.Update(
                pedido.Name,
                pedido.Sku,
                pedido.CategoryIds,
                pedido.SalePrice,
                pedido.Barcode,
                pedido.CostPrice,
                pedido.UnitOfMeasure,
                pedido.IsActive && pedido.DeletedAt is null,
                pedido.Ncm,
                pedido.Cfop,
                pedido.Origem,
                pedido.Csosn,
                pedido.Cest,
                pedido.PisCst,
                pedido.CofinsCst,
                pedido.IbsCbsCst,
                pedido.CClassTrib,
                pedido.IcmsCst,
                pedido.AliquotaIcms,
                atualizarDadosFiscais: true);
        }

        atual.AplicarTrilhaCentral(quando, pedido.DeletedAt);
        MarcarEmpresa(atual, empresaId);
        await CatalogoPosicao.GravarAsync(
            _db,
            atual.Id,
            pedido.LojaId,
            pedido.SalePrice,
            pedido.CostPrice,
            pedido.StockQuantity,
            quando,
            espalharPreco: true,
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await MapearProdutoAsync(atual, pedido.LojaId, cancellationToken);
    }

    public async Task<FormaCatalogo> UpsertFormaAsync(FormaCatalogo pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, pedido.LojaId, cancellationToken);
        ExigirId(pedido.Id);
        var quando = pedido.UpdatedAt ?? DateTime.UtcNow;
        var atual = await FormaAsync(empresaId, pedido.Id, cancellationToken);
        if (atual is null)
        {
            atual = FormaPagamento.Criar(
                pedido.Id,
                pedido.Descricao,
                pedido.CalculaTroco,
                pedido.IsParcela,
                pedido.CorRgbBotao,
                pedido.Ordem,
                pedido.IsEnable,
                pedido.CodigoTpag);
            _db.Add(atual);
        }
        else
        {
            atual.Atualizar(
                pedido.Descricao,
                pedido.CalculaTroco,
                pedido.IsParcela,
                pedido.CorRgbBotao,
                pedido.Ordem,
                pedido.IsEnable,
                pedido.CodigoTpag);
        }

        atual.AplicarCentral(
            atual.Descricao,
            atual.CalculaTroco,
            atual.IsParcela,
            atual.CorRgbBotao,
            atual.Ordem,
            atual.IsEnable,
            atual.CodigoTpag,
            quando,
            pedido.DeletedAt);
        MarcarEmpresa(atual, empresaId);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(atual, pedido.LojaId);
    }

    public async Task SemearAsync(Guid lojaId, SemeaduraCatalogo pedido, CancellationToken cancellationToken)
    {
        if (await TemCadastroAsync(await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken), cancellationToken))
            throw new RecusaApiException("Loja já possui cadastro.", StatusCodes.Status409Conflict);

        await using var transacao = await _db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var categoria in pedido.Categorias)
        {
            categoria.LojaId = lojaId;
            await UpsertCategoriaAsync(categoria, cancellationToken);
        }

        foreach (var forma in pedido.FormasPagamento)
        {
            forma.LojaId = lojaId;
            await UpsertFormaAsync(forma, cancellationToken);
        }

        foreach (var produto in pedido.Produtos)
        {
            produto.LojaId = lojaId;
            await UpsertProdutoAsync(produto, cancellationToken);
        }

        foreach (var imagens in pedido.Imagens ?? [])
            await AplicarImagensAsync(lojaId, imagens, cancellationToken);

        await transacao.CommitAsync(cancellationToken);
    }

    public async Task<CatalogoRemoto> ObterAsync(Guid lojaId, DateTime? desde, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var categorias = await _db.Categories
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId)
            .Where(item => desde == null || item.UpdatedAt > desde || item.DeletedAt > desde)
            .ToListAsync(cancellationToken);
        var produtosConsulta = _db.Products
            .Include(item => item.Categories)
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId);
        if (desde is DateTime cursor)
        {
            var precosNovos = _db.PrecosLoja.Where(item => item.LojaId == lojaId && item.UpdatedAt > cursor).Select(item => item.ProductId);
            var saldosNovos = _db.SaldosLoja.Where(item => item.LojaId == lojaId && item.UpdatedAt > cursor).Select(item => item.ProductId);
            produtosConsulta = produtosConsulta.Where(item =>
                item.UpdatedAt > cursor
                || item.DeletedAt > cursor
                || precosNovos.Contains(item.Id)
                || saldosNovos.Contains(item.Id));
        }

        var produtos = await produtosConsulta.ToListAsync(cancellationToken);
        var formas = await _db.FormasPagamento
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId)
            .Where(item => desde == null || item.UpdatedAt > desde || item.DeletedAt > desde)
            .ToListAsync(cancellationToken);
        var ids = produtos.Select(item => item.Id).ToList();
        var precos = await _db.PrecosLoja.Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId)).ToListAsync(cancellationToken);
        var saldos = await _db.SaldosLoja.Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId)).ToListAsync(cancellationToken);

        var empresa = await _db.Empresas.FirstAsync(item => item.Id == empresaId, cancellationToken);
        return new CatalogoRemoto
        {
            Categorias = categorias.Select(item => Mapear(item, lojaId)).ToList(),
            Produtos = produtos.Select(item => Mapear(item, lojaId, precos.FirstOrDefault(preco => preco.ProductId == item.Id), saldos.FirstOrDefault(saldo => saldo.ProductId == item.Id))).ToList(),
            FormasPagamento = formas.Select(item => Mapear(item, lojaId)).ToList(),
            Imagens = await ImagensAlteradasAsync(empresaId, desde, cancellationToken),
            Fiscal = new FiscalCatalogo
            {
                Crt = empresa.Crt,
                AliquotaPis = empresa.AliquotaPis,
                AliquotaCofins = empresa.AliquotaCofins
            }
        };
    }

    public async Task<ImagensProdutoCatalogo> AplicarImagensAsync(
        Guid lojaId,
        ImagensProdutoCatalogo pedido,
        CancellationToken cancellationToken)
    {
        ExigirId(pedido.ProductId);
        pedido.Imagens ??= [];
        ValidarImagens(pedido);
        var produto = await ProdutoAsync(await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken), pedido.ProductId, cancellationToken)
            ?? throw new RecusaApiException("Produto não encontrado.");
        if (produto.DeletedAt is not null)
            throw new RecusaApiException("Produto removido na central.");

        var existentes = await _db.ProductImages
            .Where(item => item.ProductId == pedido.ProductId)
            .ToListAsync(cancellationToken);
        if (existentes.Count > 0 && pedido.UpdatedAt <= existentes.Max(item => item.UpdatedAt))
        {
            return MapearImagens(
                pedido.ProductId,
                existentes.Where(item => item.DeletedAt == null),
                existentes.Max(item => item.UpdatedAt));
        }

        var recebidos = pedido.Imagens.Select(item => item.Id).ToHashSet();
        foreach (var atual in existentes)
        {
            if (!recebidos.Contains(atual.Id))
                atual.Encerrar(pedido.UpdatedAt, sincronizada: true);
        }

        foreach (var imagem in pedido.Imagens)
        {
            var atual = existentes.FirstOrDefault(item => item.Id == imagem.Id);
            if (atual is null)
            {
                _db.Add(ProductImage.Receber(
                    imagem.Id,
                    pedido.ProductId,
                    imagem.Ordem,
                    imagem.Conteudo,
                    imagem.EhVitrine,
                    pedido.UpdatedAt));
            }
            else
            {
                atual.Regravar(imagem.Ordem, imagem.Conteudo, imagem.EhVitrine, pedido.UpdatedAt);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapearImagens(pedido.ProductId, pedido.Imagens.Select(item => (item.Id, item.Ordem, item.Conteudo, item.EhVitrine)), pedido.UpdatedAt);
    }

    private async Task<List<ImagensProdutoCatalogo>> ImagensAlteradasAsync(
        Guid empresaId,
        DateTime? desde,
        CancellationToken cancellationToken)
    {
        var produtos = _db.Products
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId)
            .Select(item => item.Id);
        var alterados = await _db.ProductImages
            .Where(item => produtos.Contains(item.ProductId))
            .Where(item => desde == null || item.UpdatedAt > desde || item.DeletedAt > desde)
            .Select(item => item.ProductId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (alterados.Count == 0)
            return [];

        var trilha = await _db.ProductImages
            .Where(item => alterados.Contains(item.ProductId))
            .Select(item => new { item.ProductId, item.UpdatedAt })
            .ToListAsync(cancellationToken);
        var vivas = await _db.ProductImages
            .Where(item => alterados.Contains(item.ProductId) && item.DeletedAt == null)
            .ToListAsync(cancellationToken);

        return alterados.Select(id => MapearImagens(
            id,
            vivas.Where(item => item.ProductId == id),
            trilha.Where(item => item.ProductId == id).Max(item => item.UpdatedAt))).ToList();
    }

    private static void ValidarImagens(ImagensProdutoCatalogo pedido)
    {
        if (pedido.Imagens.Count > ProductImage.Maximo)
            throw new RecusaApiException("O produto aceita até cinco imagens.");
        if (pedido.Imagens.Count(item => item.EhVitrine) > 1)
            throw new RecusaApiException("Só uma imagem pode ir para a venda.");
        if (pedido.Imagens.Select(item => item.Id).Distinct().Count() != pedido.Imagens.Count)
            throw new RecusaApiException("Imagem repetida no produto.");

        foreach (var imagem in pedido.Imagens)
        {
            ExigirId(imagem.Id);
            if (imagem.Conteudo.Length > ProductImage.TetoBase64)
                throw new RecusaApiException("A imagem passa do tamanho permitido.");
            try
            {
                Convert.FromBase64String(imagem.Conteudo);
            }
            catch (FormatException)
            {
                throw new RecusaApiException("Imagem inválida.");
            }
        }
    }

    public async Task<PrecoCatalogo> AplicarPrecoAsync(Guid lojaId, PrecoCatalogo pedido, CancellationToken cancellationToken)
    {
        ExigirId(pedido.Id);
        var produto = await ProdutoAsync(await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken), pedido.Id, cancellationToken)
            ?? throw new RecusaApiException("Produto não encontrado.");
        if (produto.DeletedAt is not null)
            throw new RecusaApiException("Produto removido na central.");

        var existente = await _db.PrecosLoja.FirstOrDefaultAsync(
            item => item.ProductId == produto.Id && item.LojaId == lojaId,
            cancellationToken);
        if (existente is not null && pedido.UpdatedAt <= existente.UpdatedAt)
            return new PrecoCatalogo { Id = produto.Id, SalePrice = existente.SalePrice, UpdatedAt = existente.UpdatedAt };

        var preco = await CatalogoPosicao.DefinirPrecoAsync(
            _db,
            produto.Id,
            lojaId,
            pedido.SalePrice,
            existente?.CostPrice,
            pedido.UpdatedAt,
            forcar: true,
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return new PrecoCatalogo { Id = produto.Id, SalePrice = preco.SalePrice, UpdatedAt = preco.UpdatedAt };
    }

    private async Task<bool> TemCadastroAsync(Guid empresaId, CancellationToken cancellationToken)
        => await _db.Categories.AnyAsync(item => EF.Property<Guid>(item, "EmpresaId") == empresaId, cancellationToken)
           || await _db.Products.AnyAsync(item => EF.Property<Guid>(item, "EmpresaId") == empresaId, cancellationToken)
           || await _db.FormasPagamento.AnyAsync(
               item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.Id != FormaPagamento.IdCashback,
               cancellationToken);

    private Task<Category?> CategoriaAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => _db.Categories.FirstOrDefaultAsync(
            item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);

    private Task<Product?> ProdutoAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => _db.Products.Include(item => item.Categories).FirstOrDefaultAsync(
            item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);

    private Task<FormaPagamento?> FormaAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => _db.FormasPagamento.FirstOrDefaultAsync(
            item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);

    private async Task ExigirCategoriasAsync(Guid empresaId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var idsValidos = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (idsValidos.Length == 0)
            return;

        var existentes = await _db.Categories
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && idsValidos.Contains(item.Id))
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        if (existentes.Count != idsValidos.Length)
            throw new RecusaApiException("Categoria não encontrada nesta loja.");
    }

    private void MarcarEmpresa(object entidade, Guid empresaId)
        => _db.Entry(entidade).Property("EmpresaId").CurrentValue = empresaId;

    private async Task<ProdutoCatalogo> MapearProdutoAsync(Product produto, Guid lojaId, CancellationToken cancellationToken)
    {
        var preco = await _db.PrecosLoja.FirstOrDefaultAsync(item => item.ProductId == produto.Id && item.LojaId == lojaId, cancellationToken);
        var saldo = await _db.SaldosLoja.FirstOrDefaultAsync(item => item.ProductId == produto.Id && item.LojaId == lojaId, cancellationToken);
        return Mapear(produto, lojaId, preco, saldo);
    }

    private static void ExigirId(Guid id)
    {
        if (id == Guid.Empty)
            throw new RecusaApiException("Identificador é obrigatório.");
    }

    private static CategoriaCatalogo Mapear(Category categoria, Guid lojaId) => new()
    {
        Id = categoria.Id,
        LojaId = lojaId,
        Name = categoria.Name,
        Description = categoria.Description,
        SortOrder = categoria.SortOrder,
        IsActive = categoria.IsActive,
        IsDefault = categoria.IsDefault,
        UpdatedAt = categoria.UpdatedAt,
        DeletedAt = categoria.DeletedAt
    };

    private static ProdutoCatalogo Mapear(Product produto, Guid lojaId, PrecoLoja? preco, SaldoLoja? saldo)
    {
        var trilha = produto.UpdatedAt;
        if (preco is not null && preco.UpdatedAt > trilha)
            trilha = preco.UpdatedAt;
        return new ProdutoCatalogo
        {
            Id = produto.Id,
            LojaId = lojaId,
            Name = produto.Name,
            Sku = produto.Sku,
            Barcode = produto.Barcode,
            CategoryIds = produto.CategoryIds.ToList(),
            SalePrice = preco?.SalePrice ?? 0,
            CostPrice = preco?.CostPrice,
            StockQuantity = saldo?.Quantity ?? 0,
            UnitOfMeasure = produto.UnitOfMeasure,
            IsActive = produto.IsActive,
            Ncm = produto.Ncm,
            Cfop = produto.Cfop,
            Origem = produto.Origem,
            Csosn = produto.Csosn,
            Cest = produto.Cest,
            PisCst = produto.PisCst,
            CofinsCst = produto.CofinsCst,
            IbsCbsCst = produto.IbsCbsCst,
            CClassTrib = produto.CClassTrib,
            IcmsCst = produto.IcmsCst,
            AliquotaIcms = produto.AliquotaIcms,
            UpdatedAt = trilha,
            DeletedAt = produto.DeletedAt
        };
    }

    private static ImagensProdutoCatalogo MapearImagens(
        Guid productId,
        IEnumerable<ProductImage> imagens,
        DateTime updatedAt)
        => MapearImagens(
            productId,
            imagens.Select(item => (item.Id, item.Ordem, item.Conteudo, item.EhVitrine)),
            updatedAt);

    private static ImagensProdutoCatalogo MapearImagens(
        Guid productId,
        IEnumerable<(Guid Id, int Ordem, string Conteudo, bool EhVitrine)> imagens,
        DateTime updatedAt)
        => new()
        {
            ProductId = productId,
            UpdatedAt = updatedAt,
            Imagens = imagens
                .OrderBy(item => item.Ordem)
                .Select(item => new ImagemCatalogo
                {
                    Id = item.Id,
                    Ordem = item.Ordem,
                    Conteudo = item.Conteudo,
                    EhVitrine = item.EhVitrine
                })
                .ToList()
        };

    private static FormaCatalogo Mapear(FormaPagamento forma, Guid lojaId) => new()
    {
        Id = forma.Id,
        LojaId = lojaId,
        Descricao = forma.Descricao,
        CalculaTroco = forma.CalculaTroco,
        IsParcela = forma.IsParcela,
        CorRgbBotao = forma.CorRgbBotao,
        Ordem = forma.Ordem,
        IsEnable = forma.IsEnable,
        CodigoTpag = forma.CodigoTpag,
        UpdatedAt = forma.UpdatedAt,
        DeletedAt = forma.DeletedAt
    };
}
