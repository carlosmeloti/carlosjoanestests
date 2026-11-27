using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Models;
using AcaiPos.Application.Sync;
using AcaiPos.Application.Tickets;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Application.Services;

public sealed class AuthService
{
    private readonly IPosDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ICurrentSession _session;
    private readonly IAuditService _audit;

    public AuthService(
        IPosDbContext db,
        IPasswordHasher hasher,
        ICurrentSession session,
        IAuditService audit)
    {
        _db = db;
        _hasher = hasher;
        _session = session;
        _audit = audit;
    }

    public async Task<LoginResultDto> LoginAsync(string username, string pin, CancellationToken cancellationToken = default)
    {
        var normalized = username.Trim().ToLowerInvariant();
        var user = _db.Users.FirstOrDefault(u => u.Username == normalized && u.DeletedAt == null)
            ?? throw new DomainException("Usuário ou PIN inválido.");

        if (!user.IsActive)
            throw new DomainException("Usuário inativo.");

        if (!_hasher.Verify(pin, user.PinHash))
            throw new DomainException("Usuário ou PIN inválido.");

        var terminal = _db.Terminals.FirstOrDefault(t => t.IsActive && t.DeletedAt == null)
            ?? throw new DomainException("Nenhum terminal configurado.");

        var store = _db.Stores.FirstOrDefault(s => s.Id == terminal.StoreId)
            ?? throw new DomainException("Loja do terminal não encontrada.");

        var openCash = _db.CashRegisters.FirstOrDefault(c =>
            c.TerminalId == terminal.Id && c.Status == CashRegisterStatus.Open);

        _session.SetUser(user);
        _session.SetTerminal(terminal, store);
        _session.SetCashRegister(openCash);

        await _audit.LogAsync("LOGIN", nameof(user), user.Id, $"Usuário {user.Username} autenticado.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        return new LoginResultDto(
            user.Id,
            user.Name,
            user.Username,
            user.Role,
            terminal.Id,
            terminal.Code,
            store.Id,
            store.Name,
            openCash is not null);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        if (_session.CurrentUser is not null)
        {
            await _audit.LogAsync(
                "LOGOUT",
                "User",
                _session.CurrentUser.Id,
                $"Usuário {_session.CurrentUser.Username} saiu.",
                cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        _session.Clear();
    }
}

public sealed class CatalogService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly IAuditService _audit;
    private readonly IAvisoCatalogo _aviso;
    private int _geracaoVista;

    public CatalogService(IPosDbContext db, ICurrentSession session, IAuditService audit, IAvisoCatalogo aviso)
    {
        _db = db;
        _session = session;
        _audit = audit;
        _aviso = aviso;
    }

    public void RecarregarAcompanhados()
    {
        var geracao = _aviso.Geracao;
        if (geracao == _geracaoVista)
            return;

        _db.RecarregarCatalogoLocal();
        _geracaoVista = geracao;
    }

    public Task<IReadOnlyList<CategoryDto>> GetActiveCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var items = _db.Categories
            .Where(c => c.IsActive && c.DeletedAt == null)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.SortOrder, c.IsDefault))
            .ToList();

        return Task.FromResult<IReadOnlyList<CategoryDto>>(items);
    }

    public Task<IReadOnlyList<CategoryManageDto>> GetManagedCategoriesAsync(CancellationToken cancellationToken = default)
    {
        EnsureCanManage();

        var items = _db.Categories
            .Where(c => c.DeletedAt == null)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryManageDto(c.Id, c.Name, c.Description, c.SortOrder, c.IsActive, c.IsDefault))
            .ToList();

        return Task.FromResult<IReadOnlyList<CategoryManageDto>>(items);
    }

    public Task<IReadOnlyList<ProductDto>> GetSellableProductsAsync(
        Guid? categoryId = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Products.Where(p => p.IsActive && p.DeletedAt == null);

        if (categoryId.HasValue)
            query = query.Where(p => p.Categories.Any(link => link.CategoryId == categoryId.Value));

        var products = query.OrderBy(p => p.Name).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            products = products
                .Where(p =>
                    BuscaTexto.Contem(p.Name, search) ||
                    BuscaTexto.Contem(p.Sku, search) ||
                    BuscaTexto.Contem(p.Barcode, search))
                .ToList();
        }

        var described = DescribeProducts(products.Select(p => p.Id).ToList());
        var vitrines = VitrinesDe(products.Select(p => p.Id).ToList());

        var items = products
            .Select(p =>
            {
                var (ids, names) = described[p.Id];
                return new ProductDto(
                    p.Id,
                    p.Name,
                    p.Sku,
                    p.Barcode,
                    ids,
                    names,
                    p.SalePrice,
                    p.StockQuantity,
                    p.UnitOfMeasure,
                    vitrines.GetValueOrDefault(p.Id));
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<ProductDto>>(items);
    }

    public Task<IReadOnlyList<ProductManageDto>> GetManagedProductsAsync(
        Guid? categoryId = null,
        string? search = null,
        bool includeInactive = true,
        string? nome = null,
        string? sku = null,
        string? ean = null,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();

        var query = _db.Products.Where(p => p.DeletedAt == null);
        if (!includeInactive)
            query = query.Where(p => p.IsActive);

        if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            query = query.Where(p => p.Categories.Any(link => link.CategoryId == categoryId.Value));

        var products = query.OrderBy(p => p.Name).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            products = products
                .Where(p =>
                    BuscaTexto.Contem(p.Name, search) ||
                    BuscaTexto.Contem(p.Sku, search) ||
                    BuscaTexto.Contem(p.Barcode, search))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(nome))
            products = products.Where(p => BuscaTexto.Contem(p.Name, nome)).ToList();
        if (!string.IsNullOrWhiteSpace(sku))
            products = products.Where(p => BuscaTexto.Contem(p.Sku, sku)).ToList();
        if (!string.IsNullOrWhiteSpace(ean))
            products = products.Where(p => BuscaTexto.Contem(p.Barcode, ean)).ToList();
        var described = DescribeProducts(products.Select(p => p.Id).ToList());
        var items = products
            .Select(p =>
            {
                var (ids, names) = described[p.Id];
                return MapManageProduct(p, ids, names);
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<ProductManageDto>>(items);
    }

    public Task<ProductDto?> FindByBarcodeAsync(string barcode, CancellationToken cancellationToken = default)
    {
        var product = _db.Products.FirstOrDefault(p =>
            p.IsActive && p.DeletedAt == null && p.Barcode == barcode);

        if (product is null)
            return Task.FromResult<ProductDto?>(null);

        var (categoryIds, categoryName) = DescribeProducts([product.Id])[product.Id];
        return Task.FromResult<ProductDto?>(new ProductDto(
            product.Id,
            product.Name,
            product.Sku,
            product.Barcode,
            categoryIds,
            categoryName,
            product.SalePrice,
            product.StockQuantity,
            product.UnitOfMeasure,
            VitrinesDe([product.Id]).GetValueOrDefault(product.Id)));
    }

    public Task<IReadOnlyList<ImagemProdutoDto>> ListarImagensAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        var itens = _db.ProductImages
            .Where(item => item.ProductId == productId && item.DeletedAt == null)
            .OrderBy(item => item.Ordem)
            .Select(item => new ImagemProdutoDto(item.Id, item.Ordem, item.Conteudo, item.EhVitrine))
            .ToList();
        return Task.FromResult<IReadOnlyList<ImagemProdutoDto>>(itens);
    }

    public async Task SalvarImagensAsync(
        Guid productId,
        IReadOnlyList<ImagemProdutoPedido> imagens,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();
        if (imagens.Count > ProductImage.Maximo)
            throw new DomainException("O produto aceita até cinco imagens.");
        if (imagens.Count(item => item.EhVitrine) > 1)
            throw new DomainException("Só uma imagem pode ir para a venda.");

        foreach (var imagem in imagens)
        {
            if (string.IsNullOrWhiteSpace(imagem.Conteudo) || imagem.Conteudo.Length > ProductImage.TetoBase64)
                throw new DomainException("A imagem passa do tamanho permitido.");
            try
            {
                Convert.FromBase64String(imagem.Conteudo);
            }
            catch (FormatException)
            {
                throw new DomainException("Imagem inválida.");
            }
        }

        var produto = _db.Products.FirstOrDefault(item => item.Id == productId && item.DeletedAt == null)
            ?? throw new DomainException("Produto não encontrado.");
        var agora = DateTime.UtcNow;
        var atuais = _db.ProductImages.Where(item => item.ProductId == productId && item.DeletedAt == null).ToList();
        foreach (var atual in atuais)
            atual.Encerrar(agora, sincronizada: false);

        for (var indice = 0; indice < imagens.Count; indice++)
        {
            var nova = ProductImage.Criar(productId, indice + 1, imagens[indice].Conteudo, imagens[indice].EhVitrine);
            nova.AlinharPendente(agora);
            _db.Add(nova);
        }

        if (CadastroCentral())
            SyncOutbox.Enqueue(_db, SyncAggregateType.ProductImages, productId, SyncOperationKind.Upsert);

        await _audit.LogAsync("PRODUCT_IMAGES", "Product", productId, $"{produto.Sku} — {produto.Name}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private Dictionary<Guid, string> VitrinesDe(IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0)
            return [];

        return _db.ProductImages
            .Where(item => item.EhVitrine && item.DeletedAt == null && ids.Contains(item.ProductId))
            .Select(item => new { item.ProductId, item.Conteudo })
            .AsEnumerable()
            .GroupBy(item => item.ProductId)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First().Conteudo);
    }

    public async Task<CategoryManageDto> CreateCategoryAsync(
        SaveCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();
        EnsureUniqueCategoryName(request.Name);

        var category = Domain.Entities.Category.Create(request.Name, request.Description, request.SortOrder);
        if (!request.IsActive)
            category.Update(category.Name, category.Description, category.SortOrder, false);

        AplicarPadrao(category, request.IsDefault);
        _db.Add(category);
        await _audit.LogAsync("CATEGORY_CREATE", "Category", category.Id, category.Name, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        return new CategoryManageDto(category.Id, category.Name, category.Description, category.SortOrder, category.IsActive, category.IsDefault);
    }

    public async Task<CategoryManageDto> UpdateCategoryAsync(
        Guid categoryId,
        SaveCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();

        var category = _db.Categories.FirstOrDefault(c => c.Id == categoryId && c.DeletedAt == null)
            ?? throw new DomainException("Categoria não encontrada.");

        EnsureUniqueCategoryName(request.Name, categoryId);
        category.Update(request.Name, request.Description, request.SortOrder, request.IsActive);
        AplicarPadrao(category, request.IsDefault);

        await _audit.LogAsync("CATEGORY_UPDATE", "Category", category.Id, category.Name, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        return new CategoryManageDto(category.Id, category.Name, category.Description, category.SortOrder, category.IsActive, category.IsDefault);
    }

    public async Task DeactivateCategoryAsync(Guid categoryId, CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();

        var category = _db.Categories.FirstOrDefault(c => c.Id == categoryId && c.DeletedAt == null)
            ?? throw new DomainException("Categoria não encontrada.");

        var hasActiveProducts = _db.Products.Any(p =>
            p.IsActive &&
            p.DeletedAt == null &&
            p.Categories.Any(link => link.CategoryId == categoryId));

        if (hasActiveProducts)
            throw new DomainException("Existem produtos ativos nesta categoria. Desative-os antes.");

        category.Update(category.Name, category.Description, category.SortOrder, false);
        await _audit.LogAsync("CATEGORY_DEACTIVATE", "Category", category.Id, category.Name, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProductManageDto> CreateProductAsync(
        SaveProductRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();
        var categoryIds = NormalizeCategoryIds(request.CategoryIds);
        EnsureCategoriesAssignable(categoryIds);
        EnsureUniqueSku(request.Sku);
        EnsureUniqueBarcode(request.Barcode);

        var product = Domain.Entities.Product.Create(
            request.Name,
            request.Sku,
            categoryIds,
            request.SalePrice,
            request.Barcode,
            request.CostPrice,
            request.StockQuantity,
            request.UnitOfMeasure,
            request.Ncm,
            request.Cfop,
            request.Origem,
            request.Csosn,
            request.Cest,
            request.PisCst,
            request.CofinsCst,
            request.IbsCbsCst,
            request.CClassTrib,
            request.IcmsCst,
            request.AliquotaIcms);

        if (!request.IsActive)
        {
            product.Update(
                product.Name,
                product.Sku,
                categoryIds,
                product.SalePrice,
                product.Barcode,
                product.CostPrice,
                product.UnitOfMeasure,
                false);
        }

        _db.Add(product);
        await _audit.LogAsync("PRODUCT_CREATE", "Product", product.Id, $"{product.Sku} — {product.Name}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        var described = DescribeCategories(categoryIds);
        return MapManageProduct(product, described.Ids, described.Names);
    }

    public async Task<ProductManageDto> UpdateProductAsync(
        Guid productId,
        SaveProductRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        var categoryIds = NormalizeCategoryIds(request.CategoryIds);
        EnsureUniqueSku(request.Sku, productId);
        EnsureUniqueBarcode(request.Barcode, productId);

        var product = _db.Products.FirstOrDefault(p => p.Id == productId && p.DeletedAt == null)
            ?? throw new DomainException("Produto não encontrado.");

        _db.LoadProductCategories(product);
        if (CadastroCentral())
            return await AtualizarPrecoOuEstoqueAsync(product, request, cancellationToken);

        EnsureCategoriesAssignable(categoryIds, product.CategoryIds.ToHashSet());

        product.Update(
            request.Name,
            request.Sku,
            categoryIds,
            request.SalePrice,
            request.Barcode,
            request.CostPrice,
            request.UnitOfMeasure,
            request.IsActive,
            request.Ncm,
            request.Cfop,
            request.Origem,
            request.Csosn,
            request.Cest,
            request.PisCst,
            request.CofinsCst,
            request.IbsCbsCst,
            request.CClassTrib,
            request.IcmsCst,
            request.AliquotaIcms,
            atualizarDadosFiscais: true);

        await _audit.LogAsync("PRODUCT_UPDATE", "Product", product.Id, $"{product.Sku} — {product.Name}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        var described = DescribeCategories(categoryIds);
        return MapManageProduct(product, described.Ids, described.Names);
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> AjustarEstoqueAsync(
        AjusteEstoquePedido pedido,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        if (pedido.Tipo is not (StockMovementType.Entry or StockMovementType.Exit))
            throw new DomainException("Informe entrada ou saída.");

        var motivo = (pedido.Motivo ?? string.Empty).Trim();
        if (motivo.Length == 0)
            throw new DomainException("Informe o motivo.");
        if (motivo.Length > 30)
            throw new DomainException("Motivo aceita até 30 caracteres.");

        var observacao = string.IsNullOrWhiteSpace(pedido.Observacao) ? null : pedido.Observacao.Trim();
        if (observacao is { Length: > 250 })
            throw new DomainException("Detalhes aceitam até 250 caracteres.");

        if (pedido.Linhas is null || pedido.Linhas.Count == 0)
            throw new DomainException("Informe ao menos um produto.");

        var linhas = pedido.Linhas
            .Select(linha => (linha.ProdutoId, Quantidade: decimal.Round(linha.Quantidade, 3)))
            .ToList();
        if (linhas.Any(linha => linha.ProdutoId == Guid.Empty || linha.Quantidade <= 0))
            throw new DomainException("Informe a quantidade de cada produto.");
        if (linhas.Select(linha => linha.ProdutoId).Distinct().Count() != linhas.Count)
            throw new DomainException("Produto repetido na operação.");

        var produtos = new List<Domain.Entities.Product>();
        foreach (var linha in linhas)
        {
            var produto = _db.Products.FirstOrDefault(item => item.Id == linha.ProdutoId && item.DeletedAt == null)
                ?? throw new DomainException("Produto não encontrado.");
            produtos.Add(produto);
        }

        for (var i = 0; i < linhas.Count; i++)
        {
            var saldo = produtos[i].StockQuantity;
            if (pedido.ZerarNegativos && saldo < 0)
                saldo = 0;

            var delta = pedido.Tipo == StockMovementType.Entry ? linhas[i].Quantidade : -linhas[i].Quantidade;
            if (saldo + delta < 0)
                throw new DomainException($"Estoque insuficiente para {produtos[i].Name}.");
        }

        var operacaoId = Guid.NewGuid();
        var operadorId = _session.CurrentUser!.Id;
        var saldos = new Dictionary<Guid, decimal>();
        for (var i = 0; i < linhas.Count; i++)
        {
            var produto = produtos[i];
            Domain.Entities.StockMovement? zeragem = null;
            if (pedido.ZerarNegativos && produto.StockQuantity < 0)
            {
                var deltaZeragem = -produto.StockQuantity;
                zeragem = Domain.Entities.StockMovement.Create(
                    produto,
                    StockMovementType.Adjustment,
                    deltaZeragem,
                    Domain.Entities.StockMovement.MotivoZeragem,
                    operatorId: operadorId,
                    operacaoId: operacaoId);
            }

            var deltaManual = pedido.Tipo == StockMovementType.Entry ? linhas[i].Quantidade : -linhas[i].Quantidade;
            var manual = Domain.Entities.StockMovement.Create(
                produto,
                pedido.Tipo,
                deltaManual,
                motivo,
                operatorId: operadorId,
                observacao: observacao,
                operacaoId: operacaoId);

            if (zeragem is not null)
            {
                zeragem.LigarMovimentoManual(manual.Id);
                _db.Add(zeragem);
                SyncOutbox.Enqueue(_db, SyncAggregateType.StockMovement, zeragem.Id, SyncOperationKind.Upsert);
            }

            _db.Add(manual);
            SyncOutbox.Enqueue(_db, SyncAggregateType.StockMovement, manual.Id, SyncOperationKind.Upsert);
            saldos[produto.Id] = produto.StockQuantity;
        }

        await _audit.LogAsync("STOCK_ADJUST", "StockMovement", operacaoId, motivo, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return saldos;
    }

    public Task<IReadOnlyList<AjusteEstoqueConsulta>> ConsultarAjustesAsync(
        DateTime de,
        DateTime ate,
        StockMovementType? tipo,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ate.Date < de.Date)
            throw new DomainException("A data final é anterior à inicial.");
        if (tipo is not (null or StockMovementType.Entry or StockMovementType.Exit))
            throw new DomainException("Informe entrada ou saída.");

        var inicio = DateTime.SpecifyKind(de.Date, DateTimeKind.Local).ToUniversalTime();
        var fim = DateTime.SpecifyKind(ate.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
        var manuais = _db.StockMovements
            .Where(movimento =>
                movimento.DeletedAt == null &&
                movimento.OccurredAt >= inicio &&
                movimento.OccurredAt < fim &&
                (movimento.Type == StockMovementType.Entry || movimento.Type == StockMovementType.Exit))
            .ToList();
        if (tipo is StockMovementType filtro)
            manuais = manuais.Where(movimento => movimento.Type == filtro).ToList();

        IReadOnlyList<AjusteEstoqueConsulta> consultas = manuais
            .GroupBy(movimento => movimento.OperacaoId ?? movimento.Id)
            .Select(grupo =>
            {
                var cabeca = grupo.OrderBy(movimento => movimento.OccurredAt).ThenBy(movimento => movimento.Id).First();
                return new AjusteEstoqueConsulta(
                    grupo.Key,
                    cabeca.OccurredAt,
                    cabeca.Type,
                    cabeca.Reason,
                    string.IsNullOrWhiteSpace(cabeca.Observacao) ? null : cabeca.Observacao.Trim(),
                    grupo.Count());
            })
            .OrderByDescending(consulta => consulta.OcorridoEm)
            .ThenBy(consulta => consulta.Motivo)
            .ToList();
        return Task.FromResult(consultas);
    }

    public Task<AjusteEstoqueRelatorio?> ObterAjusteAsync(Guid operacaoId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (operacaoId == Guid.Empty)
            return Task.FromResult<AjusteEstoqueRelatorio?>(null);

        var manuais = _db.StockMovements
            .Where(movimento =>
                movimento.DeletedAt == null &&
                (movimento.OperacaoId == operacaoId || movimento.Id == operacaoId) &&
                (movimento.Type == StockMovementType.Entry || movimento.Type == StockMovementType.Exit))
            .OrderBy(movimento => movimento.OccurredAt)
            .ThenBy(movimento => movimento.Id)
            .ToList();
        if (manuais.Count == 0)
            return Task.FromResult<AjusteEstoqueRelatorio?>(null);

        var produtos = manuais.Select(movimento => movimento.ProductId).Distinct().ToList();
        var nomes = _db.Products
            .Where(produto => produtos.Contains(produto.Id))
            .ToDictionary(produto => produto.Id, produto => (produto.Name, produto.Sku));
        var itens = manuais
            .Select(movimento =>
            {
                var conhecido = nomes.TryGetValue(movimento.ProductId, out var produto);
                return new AjusteEstoqueItemRelatorio(
                    conhecido && !string.IsNullOrWhiteSpace(produto.Name) ? produto.Name : "Produto",
                    conhecido ? produto.Sku : string.Empty,
                    decimal.Abs(movimento.Quantity));
            })
            .ToList();
        var cabeca = manuais[0];
        return Task.FromResult<AjusteEstoqueRelatorio?>(new AjusteEstoqueRelatorio(
            operacaoId,
            cabeca.OccurredAt,
            cabeca.Type,
            cabeca.Reason,
            string.IsNullOrWhiteSpace(cabeca.Observacao) ? null : cabeca.Observacao.Trim(),
            itens));
    }

    public async Task DeactivateProductAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        RecusarCadastroMestre();

        var product = _db.Products.FirstOrDefault(p => p.Id == productId && p.DeletedAt == null)
            ?? throw new DomainException("Produto não encontrado.");

        _db.LoadProductCategories(product);

        product.Update(
            product.Name,
            product.Sku,
            product.CategoryIds.ToList(),
            product.SalePrice,
            product.Barcode,
            product.CostPrice,
            product.UnitOfMeasure,
            false);

        await _audit.LogAsync("PRODUCT_DEACTIVATE", "Product", product.Id, product.Name, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static ProductManageDto MapManageProduct(
        Domain.Entities.Product product,
        IReadOnlyList<Guid> categoryIds,
        string categoryName)
        => new(
            product.Id,
            product.Name,
            product.Sku,
            product.Barcode,
            categoryIds,
            categoryName,
            product.SalePrice,
            product.CostPrice,
            product.StockQuantity,
            product.UnitOfMeasure,
            product.IsActive,
            product.Ncm,
            product.Cfop,
            product.Origem,
            product.Csosn,
            product.Cest,
            product.PisCst,
            product.CofinsCst,
            product.IbsCbsCst,
            product.CClassTrib,
            product.IcmsCst,
            product.AliquotaIcms);

    private sealed record CategoryLabel(string Name, int SortOrder);

    private List<Guid> NormalizeCategoryIds(IReadOnlyCollection<Guid> categoryIds)
    {
        return categoryIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
    }

    private void EnsureCategoriesAssignable(IReadOnlyList<Guid> categoryIds, IReadOnlySet<Guid>? alreadyAssigned = null)
    {
        if (categoryIds.Count == 0)
            return;

        var categories = _db.Categories
            .Where(c => categoryIds.Contains(c.Id) && c.DeletedAt == null)
            .ToList();

        if (categories.Count != categoryIds.Count)
            throw new DomainException("Categoria inválida.");

        alreadyAssigned ??= new HashSet<Guid>();
        if (categories.Any(c => !c.IsActive && !alreadyAssigned.Contains(c.Id)))
            throw new DomainException("Categoria inválida ou inativa.");
    }

    private (IReadOnlyList<Guid> Ids, string Names) DescribeCategories(IReadOnlyCollection<Guid> categoryIds)
    {
        if (categoryIds.Count == 0)
            return ([], "Sem categoria");

        var labels = _db.Categories
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionary(c => c.Id, c => new CategoryLabel(c.Name, c.SortOrder));

        var ordered = categoryIds
            .Distinct()
            .Where(labels.ContainsKey)
            .OrderBy(id => labels[id].SortOrder)
            .ThenBy(id => labels[id].Name)
            .ToList();

        var names = ordered.Select(id => labels[id].Name).ToList();
        return (ordered, names.Count == 0 ? "Sem categoria" : string.Join(", ", names));
    }

    private Dictionary<Guid, (IReadOnlyList<Guid> Ids, string Names)> DescribeProducts(IReadOnlyCollection<Guid> productIds)
    {
        var result = productIds.ToDictionary(
            id => id,
            _ => ((IReadOnlyList<Guid>)[], "Sem categoria"));

        if (productIds.Count == 0)
            return result;

        var links = _db.ProductCategories.Where(link => productIds.Contains(link.ProductId)).ToList();
        var categoryIds = links.Select(link => link.CategoryId).Distinct().ToList();
        var labels = categoryIds.Count == 0
            ? new Dictionary<Guid, CategoryLabel>()
            : _db.Categories
                .Where(c => categoryIds.Contains(c.Id))
                .ToDictionary(c => c.Id, c => new CategoryLabel(c.Name, c.SortOrder));

        foreach (var group in links.GroupBy(link => link.ProductId))
        {
            var ordered = group
                .Select(link => link.CategoryId)
                .Distinct()
                .Where(labels.ContainsKey)
                .OrderBy(id => labels[id].SortOrder)
                .ThenBy(id => labels[id].Name)
                .ToList();

            var names = ordered.Select(id => labels[id].Name).ToList();
            result[group.Key] = (ordered, names.Count == 0 ? "Sem categoria" : string.Join(", ", names));
        }

        return result;
    }

    private async Task<ProductManageDto> AtualizarPrecoOuEstoqueAsync(
        Domain.Entities.Product product,
        SaveProductRequest request,
        CancellationToken cancellationToken)
    {
        var categoryIds = product.CategoryIds.ToList();
        if (!MesmoCadastroMestre(product, request, categoryIds))
            throw new DomainException("O cadastro desta loja está na central. Altere o preço de venda.");

        if (request.SalePrice != product.SalePrice)
        {
            product.DefinirPrecoVenda(request.SalePrice);
            SyncOutbox.Enqueue(_db, SyncAggregateType.ProductPrice, product.Id, SyncOperationKind.Upsert);
        }

        await _audit.LogAsync("PRODUCT_UPDATE", "Product", product.Id, $"{product.Sku} — {product.Name}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var described = DescribeCategories(categoryIds);
        return MapManageProduct(product, described.Ids, described.Names);
    }

    private static bool MesmoCadastroMestre(
        Domain.Entities.Product product,
        SaveProductRequest request,
        IReadOnlyList<Guid> categoryIds)
    {
        var categorias = product.CategoryIds.OrderBy(id => id).ToArray();
        var recebidas = categoryIds.OrderBy(id => id).ToArray();
        return product.Name == request.Name.Trim()
            && product.Sku == (string.IsNullOrWhiteSpace(request.Sku) ? string.Empty : request.Sku.Trim().ToUpperInvariant())
            && product.Barcode == (string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim())
            && product.CostPrice == request.CostPrice
            && product.UnitOfMeasure == (string.IsNullOrWhiteSpace(request.UnitOfMeasure) ? "UN" : request.UnitOfMeasure.Trim().ToUpperInvariant())
            && product.IsActive == request.IsActive
            && product.Ncm == DigitosCatalogo(request.Ncm)
            && product.Cfop == DigitosCatalogo(request.Cfop)
            && product.Origem == request.Origem
            && product.Csosn == DigitosCatalogo(request.Csosn)
            && product.Cest == (string.IsNullOrWhiteSpace(request.Cest) ? null : DigitosCatalogo(request.Cest))
            && product.PisCst == DigitosCatalogo(request.PisCst)
            && product.CofinsCst == DigitosCatalogo(request.CofinsCst)
            && product.IbsCbsCst == DigitosCatalogo(request.IbsCbsCst)
            && product.CClassTrib == DigitosCatalogo(request.CClassTrib)
            && product.IcmsCst == DigitosCatalogo(request.IcmsCst)
            && product.AliquotaIcms == decimal.Round(request.AliquotaIcms, 4)
            && categorias.SequenceEqual(recebidas);
    }

    private static string DigitosCatalogo(string? texto)
        => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());

    private bool CadastroCentral()
    {
        var inscricao = _db.InscricoesTerminais.FirstOrDefault();
        return inscricao?.Completa == true;
    }

    private void RecusarCadastroMestre()
    {
        if (CadastroCentral())
            throw new DomainException("O cadastro desta loja está na central.");
    }

    private void EnsureCanManage()
    {
        if (_session.CurrentUser is null || !_session.CurrentUser.CanManageProducts)
            throw new DomainException("Sem permissão para gerenciar o catálogo.");
    }

    private void AplicarPadrao(Domain.Entities.Category category, bool padrao)
    {
        if (padrao)
        {
            var anteriores = _db.Categories
                .Where(c => c.DeletedAt == null && c.Id != category.Id && c.IsDefault)
                .ToList();
            foreach (var anterior in anteriores)
                anterior.DefinirPadrao(false);
        }

        category.DefinirPadrao(padrao);
    }

    private void EnsureUniqueCategoryName(string name, Guid? ignoreId = null)
    {
        var normalized = name.Trim().ToLowerInvariant();
        var exists = _db.Categories.Any(c =>
            c.DeletedAt == null &&
            c.Name.ToLower() == normalized &&
            (!ignoreId.HasValue || c.Id != ignoreId.Value));

        if (exists)
            throw new DomainException("Já existe uma categoria com este nome.");
    }

    private void EnsureUniqueSku(string? sku, Guid? ignoreId = null)
    {
        if (string.IsNullOrWhiteSpace(sku))
            return;

        var normalized = sku.Trim().ToUpperInvariant();
        var exists = _db.Products.Any(p =>
            p.DeletedAt == null &&
            p.Sku == normalized &&
            (!ignoreId.HasValue || p.Id != ignoreId.Value));

        if (exists)
            throw new DomainException("SKU já cadastrado.");
    }

    private void EnsureUniqueBarcode(string? barcode, Guid? ignoreId = null)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return;

        var normalized = barcode.Trim();
        var exists = _db.Products.Any(p =>
            p.DeletedAt == null &&
            p.Barcode == normalized &&
            (!ignoreId.HasValue || p.Id != ignoreId.Value));

        if (exists)
            throw new DomainException("Código de barras já cadastrado.");
    }
}

public sealed class CashRegisterService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly IAuditService _audit;

    public CashRegisterService(IPosDbContext db, ICurrentSession session, IAuditService audit)
    {
        _db = db;
        _session = session;
        _audit = audit;
    }

    public async Task<CashRegisterSummaryDto> OpenAsync(decimal openingAmount, CancellationToken cancellationToken = default)
    {
        EnsureSession();

        if (_session.HasOpenCashRegister)
            throw new DomainException("Já existe um caixa aberto neste terminal.");

        var existing = _db.CashRegisters.FirstOrDefault(c =>
            c.TerminalId == _session.CurrentTerminal!.Id && c.Status == CashRegisterStatus.Open);

        if (existing is not null)
            throw new DomainException("Já existe um caixa aberto neste terminal.");

        var store = _session.CurrentStore ?? throw new DomainException("Loja do terminal não encontrada.");
        var cash = Domain.Entities.CashRegister.Open(
            _session.CurrentTerminal!.Id,
            store.Id,
            _session.CurrentUser!.Id,
            openingAmount);

        _db.Add(cash);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashRegister, cash.Id, SyncOperationKind.Upsert);
        _session.SetCashRegister(cash);

        await _audit.LogAsync(
            "CASH_OPEN",
            "CashRegister",
            cash.Id,
            $"Abertura com {openingAmount:C}.",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        return await GetSummaryAsync(cash.Id, cancellationToken);
    }

    public async Task AddMovementAsync(
        CashMovementType type,
        decimal amount,
        string reason,
        CancellationToken cancellationToken = default)
    {
        EnsureOpenCash();
        var cash = _session.OpenCashRegister!;
        var movement = cash.AddMovement(_session.CurrentUser!.Id, type, amount, reason);
        _db.Add(movement);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashMovement, movement.Id, SyncOperationKind.Upsert);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashRegister, cash.Id, SyncOperationKind.Upsert);

        await _audit.LogAsync(
            $"CASH_{type.ToString().ToUpperInvariant()}",
            "CashMovement",
            movement.Id,
            $"{type}: {amount:C} — {reason}",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<CashMovementDto>> GetOpenMovementsAsync(CancellationToken cancellationToken = default)
    {
        if (!_session.HasOpenCashRegister)
            return Task.FromResult<IReadOnlyList<CashMovementDto>>([]);

        var cashId = _session.OpenCashRegister!.Id;
        var operators = _db.Users.ToDictionary(u => u.Id, u => u.Name);

        var items = _db.CashMovements
            .Where(m => m.CashRegisterId == cashId && m.DeletedAt == null)
            .OrderByDescending(m => m.OccurredAt)
            .AsEnumerable()
            .Select(m => new CashMovementDto(
                m.Id,
                m.Type,
                m.Type switch
                {
                    CashMovementType.Supply => "Suprimento",
                    CashMovementType.Withdrawal => "Sangria",
                    CashMovementType.Adjustment => "Ajuste",
                    _ => m.Type.ToString()
                },
                m.Amount,
                m.Reason,
                m.OccurredAt,
                operators.GetValueOrDefault(m.OperatorId, "—")))
            .ToList();

        return Task.FromResult<IReadOnlyList<CashMovementDto>>(items);
    }

    /// <summary>
    /// Saldo em dinheiro deixado pelo último ciclo fechado deste terminal.
    /// Zero quando não há ciclo anterior ou a gaveta foi encerrada zerada.
    /// </summary>
    public Task<decimal> GetCarryOverAmountAsync(CancellationToken cancellationToken = default)
    {
        EnsureSession();
        var terminalId = _session.CurrentTerminal!.Id;
        var last = _db.CashRegisters
            .Where(c => c.TerminalId == terminalId && c.DeletedAt == null && c.Status == CashRegisterStatus.Closed)
            .OrderByDescending(c => c.ClosedAt)
            .ThenByDescending(c => c.OpenedAt)
            .FirstOrDefault();

        if (last is null)
            return Task.FromResult(0m);

        var left = last.CountedAmount ?? last.ExpectedAmount ?? 0m;
        if (left < 0)
            left = 0m;

        return Task.FromResult(decimal.Round(left, 2));
    }

    public async Task<CloseCashRegisterResultDto> CloseAsync(
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        EnsureOpenCash();
        var cash = _session.OpenCashRegister!;

        var completedSales = _db.Sales
            .Where(s => s.CashRegisterId == cash.Id && s.Status == SaleStatus.Completed)
            .ToList();

        var saleIds = completedSales.Select(s => s.Id).ToHashSet();
        var payments = _db.Payments
            .Where(p => saleIds.Contains(p.SaleId) && p.Status == PaymentStatus.Confirmed)
            .ToList();

        var cashSales = SumCashDrawerSales(payments);
        var movements = _db.CashMovements.Where(m => m.CashRegisterId == cash.Id && m.DeletedAt == null).ToList();
        var supplies = movements.Where(m => m.Type == CashMovementType.Supply).Sum(m => m.Amount);
        var withdrawals = movements.Where(m => m.Type == CashMovementType.Withdrawal).Sum(m => m.Amount);

        cash.Close(_session.CurrentUser!.Id, cashSales, supplies, withdrawals, notes);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashRegister, cash.Id, SyncOperationKind.Upsert);

        await _audit.LogAsync(
            "CASH_CLOSE",
            "CashRegister",
            cash.Id,
            $"Fechamento com saldo em dinheiro {cash.CountedAmount:C}.",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        _session.SetCashRegister(null);

        return new CloseCashRegisterResultDto(
            cash.Id,
            cash.OpeningAmount,
            cash.ExpectedAmount!.Value,
            cash.CountedAmount!.Value,
            cash.DifferenceAmount!.Value,
            cash.ClosedAt!.Value);
    }

    public Task<CashRegisterSummaryDto?> GetOpenSummaryAsync(CancellationToken cancellationToken = default)
    {
        if (!_session.HasOpenCashRegister)
            return Task.FromResult<CashRegisterSummaryDto?>(null);

        return GetSummaryAsync(_session.OpenCashRegister!.Id, cancellationToken)!;
    }

    public Task<IReadOnlyList<CashSessionListItemDto>> ListSessionsAsync(CancellationToken cancellationToken = default)
    {
        EnsureSession();
        var terminalId = _session.CurrentTerminal!.Id;
        var operators = _db.Users.ToDictionary(u => u.Id, u => u.Name);

        var items = _db.CashRegisters
            .Where(c => c.TerminalId == terminalId && c.DeletedAt == null)
            .OrderByDescending(c => c.OpenedAt)
            .AsEnumerable()
            .Select(c =>
            {
                var isOpen = c.Status == CashRegisterStatus.Open;
                var operatorName = operators.GetValueOrDefault(c.OperatorId, "—");
                var (periodPrefix, statusText) = FormatSessionParts(c.OpenedAt, c.ClosedAt, isOpen);
                return new CashSessionListItemDto(
                    c.Id,
                    c.OpenedAt,
                    c.ClosedAt,
                    operatorName,
                    isOpen,
                    periodPrefix,
                    statusText,
                    $"Operador: {operatorName}");
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<CashSessionListItemDto>>(items);
    }

    public Task<CashSessionDetailDto?> GetSessionDetailAsync(Guid cashRegisterId, CancellationToken cancellationToken = default)
    {
        EnsureSession();
        var cash = _db.CashRegisters.FirstOrDefault(c => c.Id == cashRegisterId && c.DeletedAt == null);
        if (cash is null || cash.TerminalId != _session.CurrentTerminal!.Id)
            return Task.FromResult<CashSessionDetailDto?>(null);

        return Task.FromResult<CashSessionDetailDto?>(BuildSessionDetail(cash));
    }

    public async Task RemoveMovementAsync(Guid cashRegisterId, Guid movementId, CancellationToken cancellationToken = default)
    {
        EnsureOpenCash();
        var cash = _session.OpenCashRegister!;
        if (cash.Id != cashRegisterId)
            throw new DomainException("Só é possível excluir movimentação do caixa aberto.");

        var movement = _db.CashMovements.FirstOrDefault(m =>
            m.Id == movementId && m.CashRegisterId == cash.Id && m.DeletedAt == null)
            ?? throw new DomainException("Movimentação não encontrada.");

        cash.RemoveMovement(movement);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashMovement, movement.Id, SyncOperationKind.SoftDelete);
        SyncOutbox.Enqueue(_db, SyncAggregateType.CashRegister, cash.Id, SyncOperationKind.Upsert);

        await _audit.LogAsync(
            "CASH_MOVEMENT_DELETE",
            "CashMovement",
            movement.Id,
            $"{movement.Type}: {movement.Amount:C} — {movement.Reason}",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    private Task<CashRegisterSummaryDto> GetSummaryAsync(Guid cashRegisterId, CancellationToken cancellationToken)
    {
        var cash = _db.CashRegisters.First(c => c.Id == cashRegisterId);
        var operatorName = _db.Users.FirstOrDefault(u => u.Id == cash.OperatorId)?.Name ?? "—";
        var terminalCode = _db.Terminals.FirstOrDefault(t => t.Id == cash.TerminalId)?.Code ?? "—";

        var completedSales = _db.Sales
            .Where(s => s.CashRegisterId == cash.Id && s.Status == SaleStatus.Completed)
            .ToList();
        var saleIds = completedSales.Select(s => s.Id).ToHashSet();
        var payments = _db.Payments
            .Where(p => saleIds.Contains(p.SaleId) && p.Status == PaymentStatus.Confirmed)
            .ToList();

        var cashSales = SumCashDrawerSales(payments);

        var movements = _db.CashMovements.Where(m => m.CashRegisterId == cash.Id && m.DeletedAt == null).ToList();
        var supplies = movements.Where(m => m.Type == CashMovementType.Supply).Sum(m => m.Amount);
        var withdrawals = movements.Where(m => m.Type == CashMovementType.Withdrawal).Sum(m => m.Amount);
        var expected = cash.OpeningAmount + cashSales + supplies - withdrawals;

        return Task.FromResult(new CashRegisterSummaryDto(
            cash.Id,
            cash.OpenedAt,
            cash.OpeningAmount,
            operatorName,
            terminalCode,
            cashSales,
            supplies,
            withdrawals,
            expected));
    }

    private CashSessionDetailDto BuildSessionDetail(Domain.Entities.CashRegister cash)
    {
        var operatorName = _db.Users.FirstOrDefault(u => u.Id == cash.OperatorId)?.Name ?? "—";
        var terminalCode = _db.Terminals.FirstOrDefault(t => t.Id == cash.TerminalId)?.Code ?? "—";
        var operators = _db.Users.ToDictionary(u => u.Id, u => u.Name);

        var completedSales = _db.Sales
            .Where(s => s.CashRegisterId == cash.Id && s.Status == SaleStatus.Completed)
            .ToList();
        var saleIds = completedSales.Select(s => s.Id).ToHashSet();
        var payments = _db.Payments
            .Where(p => saleIds.Contains(p.SaleId) && p.Status == PaymentStatus.Confirmed)
            .ToList();

        var cashSales = SumCashDrawerSales(payments);
        var totalSold = payments.Sum(p => p.Amount);
        var paymentTotals = payments
            .GroupBy(p => string.IsNullOrWhiteSpace(p.Descricao) ? "—" : p.Descricao)
            .Select(g => new PaymentTotalDto(g.Key, g.Sum(x => x.Amount)))
            .OrderBy(x => x.Label)
            .ToList();

        var movements = _db.CashMovements
            .Where(m => m.CashRegisterId == cash.Id && m.DeletedAt == null)
            .OrderBy(m => m.OccurredAt)
            .ToList();
        var supplies = movements.Where(m => m.Type == CashMovementType.Supply).Sum(m => m.Amount);
        var withdrawals = movements.Where(m => m.Type == CashMovementType.Withdrawal).Sum(m => m.Amount);
        var cashBalance = decimal.Round(cash.OpeningAmount + cashSales + supplies - withdrawals, 2);
        var generalBalance = decimal.Round(cash.OpeningAmount + totalSold + supplies - withdrawals, 2);

        return new CashSessionDetailDto(
            cash.Id,
            cash.OpenedAt,
            cash.ClosedAt,
            cash.Status == CashRegisterStatus.Open,
            operatorName,
            terminalCode,
            cash.OpeningAmount,
            totalSold,
            supplies,
            withdrawals,
            cashBalance,
            generalBalance,
            paymentTotals,
            ToSessionMovements(movements, CashMovementType.Withdrawal, operators),
            ToSessionMovements(movements, CashMovementType.Supply, operators));
    }

    private static IReadOnlyList<CashSessionMovementDto> ToSessionMovements(
        IEnumerable<Domain.Entities.CashMovement> movements,
        CashMovementType type,
        IReadOnlyDictionary<Guid, string> operators)
    {
        return movements
            .Where(m => m.Type == type)
            .Select(m => new CashSessionMovementDto(
                m.Id,
                m.Amount,
                m.Reason,
                m.OccurredAt,
                operators.GetValueOrDefault(m.OperatorId, "—")))
            .ToList();
    }

    private static (string PeriodPrefix, string StatusText) FormatSessionParts(DateTime openedAt, DateTime? closedAt, bool isOpen)
    {
        var opened = ToLocal(openedAt);
        var status = isOpen || closedAt is null
            ? "aberto"
            : ToLocal(closedAt.Value).ToString("dd/MM/yyyy HH:mm");
        return ($"{opened:dd/MM/yyyy HH:mm} — ", status);
    }

    private static DateTime ToLocal(DateTime value)
        => value.Kind == DateTimeKind.Local
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();

    private decimal SumCashDrawerSales(IEnumerable<Domain.Entities.Payment> payments)
    {
        var cashIds = _db.FormasPagamento
            .Where(f => f.CalculaTroco)
            .Select(f => f.Id)
            .ToHashSet();

        return payments.Where(p => cashIds.Contains(p.FormaPagamentoId)).Sum(p => p.Amount);
    }

    private void EnsureSession()
    {
        if (!_session.IsAuthenticated || _session.CurrentTerminal is null)
            throw new DomainException("Sessão inválida. Faça login novamente.");
    }

    private void EnsureOpenCash()
    {
        EnsureSession();
        if (!_session.HasOpenCashRegister)
            throw new DomainException("Não há caixa aberto.");
    }
}

public sealed class SaleService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly ITicketNumberGenerator _tickets;
    private readonly IAuditService _audit;
    private readonly IPasswordHasher _hasher;

    public SaleService(
        IPosDbContext db,
        ICurrentSession session,
        ITicketNumberGenerator tickets,
        IAuditService audit,
        IPasswordHasher hasher)
    {
        _db = db;
        _session = session;
        _tickets = tickets;
        _audit = audit;
        _hasher = hasher;
    }

    public bool CurrentUserCanCancelSales => _session.CurrentUser?.CanCancelSales == true;
    public bool CurrentUserCanApplyDiscount => _session.CurrentUser?.CanApplyDiscount == true;
    public bool CurrentUserCanChangeItemPrice => _session.CurrentUser?.CanChangeItemPrice == true;
    public bool CurrentUserCanDiscountItem => _session.CurrentUser?.CanDiscountItem == true;

    public void ValidateDiscountAuthorization(string? authorizerUsername, string? authorizerPin)
        => EnsureDiscountAuthorized(authorizerUsername, authorizerPin);

    private void EnsureDiscountAuthorized(string? authorizerUsername, string? authorizerPin)
    {
        if (_session.CurrentUser!.CanApplyDiscount)
            return;

        if (string.IsNullOrWhiteSpace(authorizerUsername) || string.IsNullOrWhiteSpace(authorizerPin))
            throw new DomainException("Desconto exige autorização de gerente ou administrador.");

        var normalized = authorizerUsername.Trim().ToLowerInvariant();
        var authorizer = _db.Users.FirstOrDefault(u => u.Username == normalized && u.DeletedAt == null)
            ?? throw new DomainException("Autorizador de desconto inválido.");

        if (!authorizer.IsActive || !_hasher.Verify(authorizerPin, authorizer.PinHash) || !authorizer.CanApplyDiscount)
            throw new DomainException("Autorização de desconto inválida.");
    }

    public async Task<SaleSummaryDto> CompleteSaleAsync(
        IReadOnlyList<CartItemDto> cartItems,
        IReadOnlyList<PaymentDraftDto> payments,
        decimal discountAmount = 0,
        string? discountAuthorizerUsername = null,
        string? discountAuthorizerPin = null,
        decimal surchargeAmount = 0,
        CancellationToken cancellationToken = default,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        decimal cashbackValor = 0,
        Guid? cashbackReservaId = null,
        TratamentoFiscalCashback? cashbackTratamento = null)
    {
        if (!_session.IsAuthenticated || _session.CurrentTerminal is null)
            throw new DomainException("Sessão inválida.");
        if (!_session.HasOpenCashRegister)
            throw new DomainException("Abra o caixa antes de vender.");
        if (cartItems.Count == 0)
            throw new DomainException("Carrinho vazio.");
        if (payments.Count == 0 && cashbackValor <= 0)
            throw new DomainException("Informe ao menos uma forma de pagamento.");

        if (discountAmount > 0)
            EnsureDiscountAuthorized(discountAuthorizerUsername, discountAuthorizerPin);

        var sale = await PrepararVendaAsync(
            cartItems,
            payments,
            discountAmount,
            surchargeAmount,
            cancellationToken,
            clienteId,
            clienteNome,
            vendedorId,
            vendedorNome,
            cashbackValor,
            cashbackReservaId,
            cashbackTratamento);
        GarantirEstoque(sale);
        return await PersistirVendaAsync(sale, cancellationToken: cancellationToken);
    }

    public async Task<Domain.Entities.Sale> PrepararVendaAsync(
        IReadOnlyList<CartItemDto> cartItems,
        IReadOnlyList<PaymentDraftDto> payments,
        decimal discountAmount,
        decimal surchargeAmount,
        CancellationToken cancellationToken = default,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        decimal cashbackValor = 0,
        Guid? cashbackReservaId = null,
        TratamentoFiscalCashback? cashbackTratamento = null)
    {
        if (!_session.IsAuthenticated || _session.CurrentTerminal is null)
            throw new DomainException("Sessão inválida.");
        if (!_session.HasOpenCashRegister)
            throw new DomainException("Abra o caixa antes de vender.");
        if (cartItems.Count == 0)
            throw new DomainException("Carrinho vazio.");
        if (payments.Count == 0 && cashbackValor <= 0)
            throw new DomainException("Informe ao menos uma forma de pagamento.");

        var store = _session.CurrentStore ?? throw new DomainException("Loja do terminal não encontrada.");
        var ticket = await _tickets.NextAsync(_session.CurrentTerminal.Id, cancellationToken);
        var sale = Domain.Entities.Sale.Create(
            _session.OpenCashRegister!.Id,
            _session.CurrentTerminal.Id,
            store.Id,
            _session.CurrentUser!.Id,
            ticket);

        foreach (var cartItem in cartItems)
        {
            var product = _db.Products.FirstOrDefault(p => p.Id == cartItem.ProductId)
                ?? throw new DomainException($"Produto {cartItem.ProductName} não encontrado.");

            sale.AdicionarLinha(product, cartItem.Quantity, cartItem.UnitPrice, cartItem.DiscountAmount);
        }

        if (surchargeAmount < 0)
            throw new DomainException("Acréscimo não pode ser negativo.");

        if (discountAmount > 0)
            sale.ApplyDiscount(discountAmount);

        if (surchargeAmount > 0)
            sale.ApplySurcharge(surchargeAmount);

        if (cashbackValor > 0 && cashbackReservaId is Guid reserva && cashbackTratamento is TratamentoFiscalCashback tratamento)
            sale.DefinirCashback(cashbackValor, reserva, tratamento);

        if (payments.Count == 0)
        {
            if (sale.Total > 0.009m)
                throw new DomainException("Informe ao menos uma forma de pagamento.");
        }
        else
        {
            var paymentSum = decimal.Round(payments.Sum(p => p.Amount), 2);
            if (Math.Abs(paymentSum - sale.Total) > 0.009m)
                throw new DomainException($"Pagamentos ({paymentSum:C}) devem totalizar a venda ({sale.Total:C}).");

            foreach (var payment in payments)
            {
                var forma = _db.FormasPagamento.FirstOrDefault(f => f.Id == payment.FormaPagamentoId && f.IsEnable)
                    ?? throw new DomainException("Forma de pagamento indisponível.");

                sale.AddPayment(forma.Id, forma.Descricao, forma.CalculaTroco, payment.Amount, payment.AmountReceived, payment.ExternalReference);
            }
        }

        if (clienteId is Guid comprador)
            sale.DefinirComprador(comprador, clienteNome ?? string.Empty);
        if (vendedorId is Guid atendente)
        {
            sale.DefinirAtendente(atendente, vendedorNome ?? string.Empty);
            var taxa = _db.Vendedores.FirstOrDefault(v => v.Id == atendente)?.Comissao ?? 0;
            sale.RegistrarComissao(taxa);
        }

        sale.Complete();
        return sale;
    }

    public void GarantirEstoque(Domain.Entities.Sale sale)
    {
        foreach (var grupo in sale.Items.GroupBy(item => item.ProductId))
        {
            var quantidade = grupo.Sum(item => item.Quantity);
            var nome = grupo.First().ProductName;
            var product = _db.Products.FirstOrDefault(p => p.Id == grupo.Key)
                ?? throw new DomainException($"Produto {nome} não encontrado.");
            if (product.StockQuantity < quantidade)
                throw new DomainException($"Estoque insuficiente para {product.Name}.");
        }
    }

    public async Task<SaleSummaryDto> PersistirVendaAsync(
        Domain.Entities.Sale sale,
        Domain.Entities.DocumentoFiscal? documento = null,
        CancellationToken cancellationToken = default)
    {
        GarantirEstoque(sale);

        foreach (var item in sale.Items)
        {
            var product = _db.Products.First(p => p.Id == item.ProductId);
            var movement = Domain.Entities.StockMovement.Create(
                product,
                StockMovementType.Sale,
                -item.Quantity,
                $"Venda {sale.TicketNumber}",
                sale.Id,
                _session.CurrentUser!.Id);
            _db.Add(movement);
            SyncOutbox.Enqueue(_db, SyncAggregateType.StockMovement, movement.Id, SyncOperationKind.Upsert);
        }

        _db.Add(sale);
        SyncOutbox.Enqueue(_db, SyncAggregateType.Sale, sale.Id, SyncOperationKind.Upsert);
        if (documento is not null)
        {
            documento.VincularVenda(sale.Id);
            _db.Add(documento);
            SyncOutbox.EnfileirarDocumento(_db, documento);
        }

        await _audit.LogAsync(
            "SALE_COMPLETE",
            "Sale",
            sale.Id,
            $"Ticket {sale.TicketNumber} total {sale.Total:C}.",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        return MapSale(sale);
    }

    public void EnsureCanCancel(string? authorizerUsername, string? authorizerPin)
    {
        if (!_session.IsAuthenticated)
            throw new DomainException("Sessão inválida.");

        ResolveCanceller(authorizerUsername, authorizerPin);
    }

    public async Task CancelSaleAsync(CancelSaleRequest request, CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new DomainException("Sessão inválida.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new DomainException("Motivo do cancelamento é obrigatório.");

        var canceller = ResolveCanceller(request.AuthorizerUsername, request.AuthorizerPin);

        var sale = _db.Sales.FirstOrDefault(s => s.Id == request.SaleId)
            ?? throw new DomainException("Venda não encontrada.");

        if (sale.Status != SaleStatus.Completed)
            throw new DomainException("Somente vendas concluídas podem ser canceladas.");

        var items = _db.SaleItems.Where(i => i.SaleId == request.SaleId).ToList();
        var payments = _db.Payments.Where(p => p.SaleId == request.SaleId).ToList();

        sale.Cancel(canceller.Id, request.Reason);
        _db.ForcarPendencia(sale);
        sale.CancelPayments(payments);

        foreach (var item in items)
        {
            var product = _db.Products.First(p => p.Id == item.ProductId);
            var movement = Domain.Entities.StockMovement.Create(
                product,
                StockMovementType.SaleReversal,
                item.Quantity,
                $"Cancelamento {sale.TicketNumber}: {request.Reason}",
                sale.Id,
                canceller.Id);
            _db.Add(movement);
            SyncOutbox.Enqueue(_db, SyncAggregateType.StockMovement, movement.Id, SyncOperationKind.Upsert);
        }

        SyncOutbox.Enqueue(_db, SyncAggregateType.Sale, sale.Id, SyncOperationKind.Upsert);

        await _audit.LogAsync(
            "SALE_CANCEL",
            "Sale",
            sale.Id,
            $"Cancelado por {canceller.Username}: {request.Reason}",
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    private Domain.Entities.User ResolveCanceller(string? authorizerUsername, string? authorizerPin)
    {
        if (_session.CurrentUser!.CanCancelSales)
            return _session.CurrentUser;

        if (string.IsNullOrWhiteSpace(authorizerUsername) || string.IsNullOrWhiteSpace(authorizerPin))
            throw new DomainException("Cancelamento exige autorização de gerente ou administrador.");

        var normalized = authorizerUsername.Trim().ToLowerInvariant();
        var authorizer = _db.Users.FirstOrDefault(u =>
            u.Username == normalized && u.DeletedAt == null)
            ?? throw new DomainException("Usuário autorizador inválido.");

        if (!authorizer.IsActive)
            throw new DomainException("Usuário autorizador inativo.");

        if (!_hasher.Verify(authorizerPin, authorizer.PinHash))
            throw new DomainException("PIN do autorizador inválido.");

        if (!authorizer.CanCancelSales)
            throw new DomainException("O autorizador não possui permissão para cancelar vendas.");

        return authorizer;
    }

    public Task<IReadOnlyList<SaleSummaryDto>> GetTodaySalesAsync(CancellationToken cancellationToken = default)
    {
        var start = DateTime.UtcNow.Date;
        var end = start.AddDays(1);

        var sales = _db.Sales
            .Where(s => s.SoldAt >= start && s.SoldAt < end)
            .OrderByDescending(s => s.SoldAt)
            .ToList();

        var result = sales.Select(MapSale).ToList();
        return Task.FromResult<IReadOnlyList<SaleSummaryDto>>(result);
    }

    public Task<IReadOnlyList<SaleHistoryItemDto>> SearchHistoryAsync(
        SaleHistoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new DomainException("Sessão inválida.");

        var query = _db.Sales.AsQueryable();

        if (filter.CashRegisterId.HasValue && filter.CashRegisterId.Value != Guid.Empty)
            query = query.Where(s => s.CashRegisterId == filter.CashRegisterId.Value);

        if (filter.FromUtc.HasValue)
            query = query.Where(s => s.SoldAt >= filter.FromUtc.Value);

        if (filter.ToUtcExclusive.HasValue)
            query = query.Where(s => s.SoldAt < filter.ToUtcExclusive.Value);

        if (filter.OperatorId.HasValue && filter.OperatorId.Value != Guid.Empty)
            query = query.Where(s => s.OperatorId == filter.OperatorId.Value);

        var terminalId = filter.TerminalId;
        if ((terminalId is null || terminalId == Guid.Empty) && _session.CurrentTerminal is not null)
            terminalId = _session.CurrentTerminal.Id;

        if (terminalId.HasValue && terminalId.Value != Guid.Empty)
            query = query.Where(s => s.TerminalId == terminalId.Value);

        if (filter.Status.HasValue)
            query = query.Where(s => s.Status == filter.Status.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(s => s.TicketNumber.ToLower().Contains(term));
        }

        if (filter.SemNfce)
        {
            query = query.Where(s => !_db.DocumentosFiscais.Any(d => d.SaleId == s.Id && d.DeletedAt == null));
        }
        else if (filter.NfceStatus.HasValue)
        {
            var nfceStatus = filter.NfceStatus.Value;
            query = query.Where(s => _db.DocumentosFiscais.Any(d =>
                d.SaleId == s.Id && d.DeletedAt == null && d.Status == nfceStatus));
        }

        var sales = query.OrderByDescending(s => s.SoldAt).Take(500).ToList();

        if (!string.IsNullOrWhiteSpace(filter.PaymentDescription))
        {
            var description = filter.PaymentDescription.Trim();
            var matchingSaleIds = _db.Payments
                .Where(p => p.Descricao == description)
                .Select(p => p.SaleId)
                .Distinct()
                .ToHashSet();

            sales = sales.Where(s => matchingSaleIds.Contains(s.Id)).ToList();
        }

        var saleIds = sales.Select(s => s.Id).ToList();
        var documentos = saleIds.Count == 0
            ? new Dictionary<Guid, Domain.Entities.DocumentoFiscal>()
            : _db.DocumentosFiscais
                .Where(d => d.SaleId != null && d.DeletedAt == null && saleIds.Contains(d.SaleId.Value))
                .ToList()
                .GroupBy(d => d.SaleId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.EmitidoEm).First());

        return Task.FromResult<IReadOnlyList<SaleHistoryItemDto>>(
            sales.Select(sale => MapHistoryItem(sale, documentos.GetValueOrDefault(sale.Id))).ToList());
    }

    public Task<SaleHistoryTotalsDto> GetHistoryTotalsAsync(
        IReadOnlyList<SaleHistoryItemDto> items,
        CancellationToken cancellationToken = default)
    {
        var completed = items.Where(i => i.Status == SaleStatus.Completed).ToList();
        var cancelled = items.Count(i => i.Status == SaleStatus.Cancelled);
        var completedTotal = completed.Sum(i => i.Total);
        var average = completed.Count == 0 ? 0m : decimal.Round(completedTotal / completed.Count, 2);

        return Task.FromResult(new SaleHistoryTotalsDto(
            items.Count,
            completed.Count,
            cancelled,
            completedTotal,
            average));
    }

    public Task<IReadOnlyList<OperatorOptionDto>> GetOperatorOptionsAsync(CancellationToken cancellationToken = default)
    {
        var items = _db.Users
            .Where(u => u.DeletedAt == null)
            .OrderBy(u => u.Name)
            .Select(u => new OperatorOptionDto(u.Id, u.Name))
            .ToList();

        return Task.FromResult<IReadOnlyList<OperatorOptionDto>>(items);
    }

    public Task<IReadOnlyList<TerminalOptionDto>> GetTerminalOptionsAsync(CancellationToken cancellationToken = default)
    {
        var items = _db.Terminals
            .Where(t => t.DeletedAt == null)
            .OrderBy(t => t.Code)
            .Select(t => new TerminalOptionDto(t.Id, t.Code, t.Name))
            .ToList();

        return Task.FromResult<IReadOnlyList<TerminalOptionDto>>(items);
    }

    public Task<IReadOnlyList<FormaPagamentoDto>> ListPaymentMethodsAsync(
        bool enabledOnly,
        CancellationToken cancellationToken = default)
    {
        var query = _db.FormasPagamento.AsQueryable();
        if (enabledOnly)
            query = query.Where(f => f.IsEnable);

        var items = query
            .OrderBy(f => f.Ordem)
            .ThenBy(f => f.Descricao)
            .Select(f => new FormaPagamentoDto(
                f.Id,
                f.Descricao,
                f.CalculaTroco,
                f.IsParcela,
                f.CorRgbBotao,
                f.Ordem,
                f.IsEnable))
            .ToList();

        return Task.FromResult<IReadOnlyList<FormaPagamentoDto>>(items);
    }

    public Task<IReadOnlyList<string>> ListPaymentDescriptionsAsync(CancellationToken cancellationToken = default)
    {
        var fromCatalog = _db.FormasPagamento
            .OrderBy(f => f.Ordem)
            .ThenBy(f => f.Descricao)
            .Select(f => f.Descricao)
            .ToList();

        var known = fromCatalog.ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var extras = _db.Payments
            .Select(p => p.Descricao)
            .Distinct()
            .ToList()
            .Where(d => !string.IsNullOrWhiteSpace(d) && !known.Contains(d))
            .OrderBy(d => d);

        return Task.FromResult<IReadOnlyList<string>>(fromCatalog.Concat(extras).ToList());
    }

    private SaleHistoryItemDto MapHistoryItem(Domain.Entities.Sale sale, Domain.Entities.DocumentoFiscal? documento = null)
    {
        var operatorName = _db.Users.FirstOrDefault(u => u.Id == sale.OperatorId)?.Name ?? "—";
        var terminalCode = _db.Terminals.FirstOrDefault(t => t.Id == sale.TerminalId)?.Code ?? "—";
        var items = _db.SaleItems.Where(i => i.SaleId == sale.Id).ToList();
        if (items.Count == 0 && sale.Items.Count > 0)
            items = sale.Items.ToList();

        var payments = _db.Payments
            .Where(p => p.SaleId == sale.Id)
            .ToList();
        if (payments.Count == 0 && sale.Payments.Count > 0)
            payments = sale.Payments.ToList();

        var paymentSummary = payments.Count == 0
            ? "—"
            : string.Join(" + ", payments
                .GroupBy(p => p.Descricao)
                .Select(g => $"{g.Key} {g.Sum(x => x.Amount):C}"));

        return new SaleHistoryItemDto(
            sale.Id,
            sale.TicketNumber,
            sale.SoldAt,
            sale.Subtotal,
            sale.DiscountAmount,
            sale.SurchargeAmount,
            sale.Total,
            sale.Status,
            StatusLabel(sale.Status),
            operatorName,
            sale.OperatorId,
            terminalCode,
            sale.TerminalId,
            items.Count,
            paymentSummary,
            payments.Sum(p => p.ChangeAmount),
            sale.CancellationReason,
            sale.CancelledByOperatorId is null
                ? null
                : _db.Users.FirstOrDefault(u => u.Id == sale.CancelledByOperatorId)?.Name,
            sale.CancelledAt,
            documento is not null,
            RotuloNfce(documento),
            documento?.Serie,
            documento?.Numero,
            documento?.Chave,
            documento?.ProtocoloCancelamento ?? documento?.Protocolo,
            documento?.CStat,
            documento?.Motivo,
            documento is { Status: StatusDocumentoFiscal.Contingencia, Protocolo: null }
                && sale.Status == SaleStatus.Completed
                && !string.IsNullOrWhiteSpace(documento.Xml),
            !string.IsNullOrWhiteSpace(documento?.Xml),
            documento is { Status: StatusDocumentoFiscal.Autorizada }
                && sale.Status == SaleStatus.Completed
                && !string.IsNullOrWhiteSpace(documento.Chave)
                && !string.IsNullOrWhiteSpace(documento.Protocolo),
            documento is { Status: StatusDocumentoFiscal.Contingencia }
                && sale.Status == SaleStatus.Completed);
    }

    private static string StatusLabel(SaleStatus status) => status switch
    {
        SaleStatus.Open => "Aberta",
        SaleStatus.Completed => "Concluída",
        SaleStatus.Cancelled => "Cancelada",
        _ => status.ToString()
    };

    private static string RotuloNfce(Domain.Entities.DocumentoFiscal? documento)
    {
        if (documento is null)
            return "—";

        var status = documento.Status switch
        {
            StatusDocumentoFiscal.Autorizada => "Autorizada",
            StatusDocumentoFiscal.Contingencia => "Contingência",
            StatusDocumentoFiscal.Rejeitada => "Rejeitada",
            StatusDocumentoFiscal.Cancelada => "Cancelada",
            _ => documento.Status.ToString()
        };

        return $"{status} {documento.Numero}";
    }

    private SaleSummaryDto MapSale(Domain.Entities.Sale sale)
    {
        var operatorName = _db.Users.FirstOrDefault(u => u.Id == sale.OperatorId)?.Name ?? "—";
        var items = _db.SaleItems.Where(i => i.SaleId == sale.Id).ToList();
        var payments = _db.Payments.Where(p => p.SaleId == sale.Id).ToList();

        // When sale was just created in memory, use navigation collections
        if (items.Count == 0 && sale.Items.Count > 0)
            items = sale.Items.ToList();
        if (payments.Count == 0 && sale.Payments.Count > 0)
            payments = sale.Payments.ToList();

        return new SaleSummaryDto(
            sale.Id,
            sale.TicketNumber,
            sale.SoldAt,
            sale.Total,
            sale.Status,
            operatorName,
            items.Select(i => new CartItemDto(i.ProductId, i.ProductName, i.ProductSku, i.Quantity, i.UnitPrice, i.Subtotal)).ToList(),
            payments.Select(p => new PaymentInfoDto(p.Descricao, p.Amount, p.ChangeAmount)).ToList(),
            sale.ChangeAmount);
    }

    public Task<DayReportDto> GetDayReportAsync(DateTime localDay, CancellationToken cancellationToken = default)
    {
        if (!_session.IsAuthenticated)
            throw new DomainException("Sessão inválida.");

        var fromUtc = DateTime.SpecifyKind(localDay.Date, DateTimeKind.Local).ToUniversalTime();
        var toUtc = fromUtc.AddDays(1);

        var sales = _db.Sales
            .Where(s => s.SoldAt >= fromUtc && s.SoldAt < toUtc)
            .ToList();

        if (_session.CurrentTerminal is not null)
            sales = sales.Where(s => s.TerminalId == _session.CurrentTerminal.Id).ToList();

        var completed = sales.Where(s => s.Status == SaleStatus.Completed).ToList();
        var cancelled = sales.Count(s => s.Status == SaleStatus.Cancelled);
        var completedIds = completed.Select(s => s.Id).ToHashSet();

        var payments = _db.Payments
            .Where(p => completedIds.Contains(p.SaleId) && p.Status == PaymentStatus.Confirmed)
            .ToList();

        var byPayment = payments
            .GroupBy(p => string.IsNullOrWhiteSpace(p.Descricao) ? "—" : p.Descricao)
            .Select(g => new DayReportPaymentDto(g.Key, g.Sum(x => x.Amount), g.Count()))
            .OrderByDescending(x => x.Amount)
            .ToList();

        var users = _db.Users.ToDictionary(u => u.Id, u => u.Name);
        var byOperator = completed
            .GroupBy(s => s.OperatorId)
            .Select(g => new DayReportOperatorDto(
                users.GetValueOrDefault(g.Key, "—"),
                g.Count(),
                g.Sum(x => x.Total)))
            .OrderByDescending(x => x.Total)
            .ToList();

        return Task.FromResult(new DayReportDto(
            localDay.Date,
            completed.Count,
            cancelled,
            completed.Sum(s => s.Subtotal),
            completed.Sum(s => s.DiscountAmount),
            completed.Sum(s => s.SurchargeAmount),
            completed.Sum(s => s.Total),
            byPayment,
            byOperator));
    }
}

public sealed class UserService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditService _audit;

    public UserService(
        IPosDbContext db,
        ICurrentSession session,
        IPasswordHasher hasher,
        IAuditService audit)
    {
        _db = db;
        _session = session;
        _hasher = hasher;
        _audit = audit;
    }

    public bool CurrentUserCanManageUsers => _session.CurrentUser?.CanManageUsers == true;

    public async Task DefinirPedidosEmBlocosAsync(bool blocos, CancellationToken cancellationToken = default)
    {
        var id = _session.CurrentUser?.Id ?? Guid.Empty;
        if (id == Guid.Empty)
            return;

        var usuario = _db.Users.FirstOrDefault(item => item.Id == id);
        if (usuario is null || usuario.PedidosEmBlocos == blocos)
            return;

        usuario.DefinirPedidosEmBlocos(blocos);
        if (!ReferenceEquals(usuario, _session.CurrentUser))
            _session.CurrentUser!.DefinirPedidosEmBlocos(blocos);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public bool CadastroCentral => _db.InscricoesTerminais.FirstOrDefault()?.Completa == true;

    public void Recarregar() => _db.RecarregarUsuarios();

    public Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        var items = _db.Users
            .Where(u => u.DeletedAt == null)
            .OrderBy(u => u.Name)
            .AsEnumerable()
            .Select(Map)
            .ToList();
        return Task.FromResult<IReadOnlyList<UserDto>>(items);
    }

    public async Task<UserDto> CreateAsync(SaveUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        EnsureCadastroLocal();
        if (string.IsNullOrWhiteSpace(request.Pin))
            throw new DomainException("PIN é obrigatório para novo usuário.");

        EnsureUniqueUsername(request.Username);
        var user = Domain.Entities.User.Create(
            request.Name,
            request.Username,
            _hasher.Hash(request.Pin),
            request.Role);

        if (!request.IsActive)
            user.Deactivate();

        _db.Add(user);
        await _audit.LogAsync("USER_CREATE", "User", user.Id, user.Username, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(user);
    }

    public async Task<UserDto> UpdateAsync(Guid userId, SaveUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        EnsureCadastroLocal();
        var user = _db.Users.FirstOrDefault(u => u.Id == userId && u.DeletedAt == null)
            ?? throw new DomainException("Usuário não encontrado.");

        user.Update(request.Name, request.Role, request.IsActive);
        if (!string.IsNullOrWhiteSpace(request.Pin))
            user.UpdatePin(_hasher.Hash(request.Pin));

        await _audit.LogAsync("USER_UPDATE", "User", user.Id, user.Username, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(user);
    }

    public async Task DeactivateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        EnsureCanManage();
        EnsureCadastroLocal();
        var user = _db.Users.FirstOrDefault(u => u.Id == userId && u.DeletedAt == null)
            ?? throw new DomainException("Usuário não encontrado.");

        if (user.Id == _session.CurrentUser!.Id)
            throw new DomainException("Não é possível desativar o usuário logado.");

        user.Deactivate();
        await _audit.LogAsync("USER_DEACTIVATE", "User", user.Id, user.Username, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private void EnsureCanManage()
    {
        if (_session.CurrentUser is null || !_session.CurrentUser.CanManageUsers)
            throw new DomainException("Sem permissão para gerenciar usuários.");
    }

    private void EnsureCadastroLocal()
    {
        if (CadastroCentral)
            throw new DomainException("Usuários desta loja vêm da central. O cadastro no PDV é só leitura.");
    }

    private void EnsureUniqueUsername(string username, Guid? ignoreId = null)
    {
        var normalized = username.Trim().ToLowerInvariant();
        var exists = _db.Users.Any(u =>
            u.DeletedAt == null &&
            u.Username == normalized &&
            (!ignoreId.HasValue || u.Id != ignoreId.Value));
        if (exists)
            throw new DomainException("Login já cadastrado.");
    }

    private static UserDto Map(Domain.Entities.User user) => new(
        user.Id,
        user.Name,
        user.Username,
        user.Role,
        user.Role switch
        {
            UserRole.Operator => "Operador",
            UserRole.AdvancedOperator => "Operador avançado",
            UserRole.Manager => "Gerente",
            UserRole.Administrator => "Administrador",
            _ => user.Role.ToString()
        },
        user.IsActive);
}

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ICurrentSession, CurrentSession>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<CatalogService>();
        services.AddSingleton<PessoaService>();
        services.AddSingleton<CashRegisterService>();
        services.AddSingleton<SaleService>();
        services.AddSingleton<DashboardService>();
        services.AddSingleton<PedidoLocalService>();
        services.AddSingleton<NfceService>();
        services.AddSingleton<ConfiguracaoService>();
        services.AddSingleton<InscricaoTerminalService>();
        services.AddSingleton<UserService>();
        services.AddSingleton<TicketService>();
        services.AddSingleton<IAuditService, AuditService>();
        services.AddSingleton<ITicketFormatter, TextTicketFormatter>();
        return services;
    }
}

public sealed class CurrentSession : ICurrentSession
{
    public Domain.Entities.User? CurrentUser { get; private set; }
    public Domain.Entities.Terminal? CurrentTerminal { get; private set; }
    public Domain.Entities.Store? CurrentStore { get; private set; }
    public Domain.Entities.CashRegister? OpenCashRegister { get; private set; }

    public bool IsAuthenticated => CurrentUser is not null;
    public bool HasOpenCashRegister => OpenCashRegister is { Status: CashRegisterStatus.Open };

    public void SetUser(Domain.Entities.User user) => CurrentUser = user;
    public void SetTerminal(Domain.Entities.Terminal terminal, Domain.Entities.Store store)
    {
        CurrentTerminal = terminal;
        CurrentStore = store;
    }

    public void SetCashRegister(Domain.Entities.CashRegister? cashRegister) => OpenCashRegister = cashRegister;

    public void Clear()
    {
        CurrentUser = null;
        CurrentTerminal = null;
        CurrentStore = null;
        OpenCashRegister = null;
    }
}

public sealed class AuditService : IAuditService
{
    private readonly IPosDbContext _db;
    private readonly ICurrentSession _session;

    public AuditService(IPosDbContext db, ICurrentSession session)
    {
        _db = db;
        _session = session;
    }

    public Task LogAsync(
        string action,
        string entityName,
        Guid? entityId = null,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        var entry = Domain.Entities.AuditEntry.Create(
            action,
            entityName,
            entityId,
            _session.CurrentUser?.Id,
            _session.CurrentTerminal?.Id,
            details);

        _db.Add(entry);
        return Task.CompletedTask;
    }
}
