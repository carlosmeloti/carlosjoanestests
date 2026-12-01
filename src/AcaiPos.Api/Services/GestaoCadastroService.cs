using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Fiscal;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class GestaoCadastroService
{
    private readonly CentralDbContext _db;
    private readonly ICatalogoService _catalogo;

    public GestaoCadastroService(CentralDbContext db, ICatalogoService catalogo)
    {
        _db = db;
        _catalogo = catalogo;
    }

    public async Task<PaginaGestao<CategoriaGestao>> ListarCategoriasAsync(
        Guid lojaId,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, campo);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = FiltrarCategorias(
            _db.Categories.Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null),
            pedido.Termo,
            pedido.Campo);
        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.SortOrder).ThenBy(item => item.Name),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        return Copiar(paginaItens, paginaItens.Itens.Select(Mapear).ToList());
    }

    public async Task<CategoriaGestao> CriarCategoriaAsync(Guid lojaId, CategoriaGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        await RecusarCategoriaRepetidaAsync(empresaId, Guid.Empty, pedido.Name, cancellationToken);
        var categoria = Category.Create(pedido.Name, pedido.Description, pedido.SortOrder);
        if (!pedido.IsActive)
            categoria.Update(pedido.Name, pedido.Description, pedido.SortOrder, false);
        categoria.DefinirPadrao(pedido.IsDefault);
        _db.Categories.Add(categoria);
        MarcarEmpresa(categoria, empresaId);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(categoria);
    }

    public async Task<CategoriaGestao> AtualizarCategoriaAsync(Guid lojaId, Guid id, CategoriaGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var categoria = await CategoriaAsync(empresaId, id, cancellationToken);
        await RecusarCategoriaRepetidaAsync(empresaId, id, pedido.Name, cancellationToken);
        categoria.Update(pedido.Name, pedido.Description, pedido.SortOrder, pedido.IsActive);
        categoria.DefinirPadrao(pedido.IsDefault);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(categoria);
    }

    public async Task<PaginaGestao<ProdutoGestao>> ListarProdutosAsync(
        Guid lojaId,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, campo);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = FiltrarProdutos(
            _db.Products.Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null),
            pedido.Termo,
            pedido.Campo);
        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.Name),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        var ids = paginaItens.Itens.Select(item => item.Id).ToList();
        if (ids.Count == 0)
            return Copiar(paginaItens, new List<ProdutoGestao>());

        var produtos = await _db.Products
            .Include(item => item.Categories)
            .Where(item => ids.Contains(item.Id))
            .ToListAsync(cancellationToken);
        produtos.Sort((esquerda, direita) => ids.IndexOf(esquerda.Id).CompareTo(ids.IndexOf(direita.Id)));
        var precos = await _db.PrecosLoja
            .Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId))
            .ToListAsync(cancellationToken);
        var saldos = await _db.SaldosLoja
            .Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId))
            .ToListAsync(cancellationToken);
        var categoriaIds = produtos.SelectMany(item => item.CategoryIds).Distinct().ToList();
        var nomes = categoriaIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Categories
                .Where(item => categoriaIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return Copiar(paginaItens, produtos.Select(item => Mapear(
            item,
            precos.FirstOrDefault(preco => preco.ProductId == item.Id),
            saldos.FirstOrDefault(saldo => saldo.ProductId == item.Id),
            nomes)).ToList());
    }

    public Task<ProdutoGestao> CriarProdutoAsync(Guid lojaId, ProdutoGestao pedido, CancellationToken cancellationToken)
        => GravarProdutoAsync(lojaId, null, pedido, cancellationToken);

    public Task<ProdutoGestao> AtualizarProdutoAsync(Guid lojaId, Guid id, ProdutoGestao pedido, CancellationToken cancellationToken)
        => GravarProdutoAsync(lojaId, id, pedido, cancellationToken);

    public async Task<ImagensProdutoGestao> ListarImagensAsync(Guid lojaId, Guid produtoId, CancellationToken cancellationToken)
    {
        await ExigirProdutoAsync(lojaId, produtoId, cancellationToken);
        var imagens = await _db.ProductImages
            .Where(item => item.ProductId == produtoId && item.DeletedAt == null)
            .OrderBy(item => item.Ordem)
            .ToListAsync(cancellationToken);
        return new ImagensProdutoGestao
        {
            Imagens = imagens.Select(item => new ImagemProdutoGestao
            {
                Id = item.Id,
                Ordem = item.Ordem,
                Conteudo = item.Conteudo,
                EhVitrine = item.EhVitrine
            }).ToList()
        };
    }

    public async Task<ImagensProdutoGestao> SalvarImagensAsync(
        Guid lojaId,
        Guid produtoId,
        ImagensProdutoGestao pedido,
        CancellationToken cancellationToken)
    {
        await ExigirProdutoAsync(lojaId, produtoId, cancellationToken);
        var recebidas = pedido.Imagens ?? [];
        var aplicadas = await _catalogo.AplicarImagensAsync(lojaId, new ImagensProdutoCatalogo
        {
            ProductId = produtoId,
            UpdatedAt = DateTime.UtcNow,
            Imagens = recebidas.Select((item, indice) => new ImagemCatalogo
            {
                Id = item.Id == Guid.Empty ? Guid.NewGuid() : item.Id,
                Ordem = indice + 1,
                Conteudo = item.Conteudo ?? string.Empty,
                EhVitrine = item.EhVitrine
            }).ToList()
        }, cancellationToken);
        return new ImagensProdutoGestao
        {
            Imagens = aplicadas.Imagens.Select(item => new ImagemProdutoGestao
            {
                Id = item.Id,
                Ordem = item.Ordem,
                Conteudo = item.Conteudo,
                EhVitrine = item.EhVitrine
            }).ToList()
        };
    }

    public async Task<PaginaGestao<ClienteGestao>> ListarClientesAsync(
        Guid lojaId,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, campo);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = FiltrarClientes(
            _db.Clientes.Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null),
            pedido.Termo,
            pedido.Campo);
        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.Nome),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        return Copiar(paginaItens, paginaItens.Itens.Select(Mapear).ToList());
    }

    public async Task<ClienteGestao> CriarClienteAsync(Guid lojaId, ClienteGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var documento = PessoaRegras.Documento(pedido.Documento);
        await RecusarDocumentoRepetidoAsync(empresaId, Guid.Empty, documento, cancellationToken);
        var cliente = Cliente.Criar(pedido.Nome, documento, pedido.Telefone, pedido.TelefoneSecundario, null);
        _db.Clientes.Add(cliente);
        MarcarEmpresa(cliente, empresaId);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(cliente);
    }

    public async Task<ClienteGestao> AtualizarClienteAsync(Guid lojaId, Guid id, ClienteGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var cliente = await ClienteAsync(empresaId, id, cancellationToken);
        var documento = PessoaRegras.Documento(pedido.Documento);
        await RecusarDocumentoRepetidoAsync(empresaId, id, documento, cancellationToken);
        cliente.Atualizar(pedido.Nome, documento, pedido.Telefone, pedido.TelefoneSecundario, cliente.Foto);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(cliente);
    }

    public async Task<PaginaGestao<FornecedorGestao>> ListarFornecedoresAsync(
        Guid lojaId,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, campo);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var consulta = FiltrarFornecedores(
            _db.Fornecedores.Where(item => item.EmpresaId == empresaId),
            pedido.Termo,
            pedido.Campo);
        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.Nome),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        return Copiar(paginaItens, paginaItens.Itens.Select(Mapear).ToList());
    }

    public async Task<FornecedorGestao> CriarFornecedorAsync(Guid lojaId, FornecedorGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var cnpj = ExigirCnpj(pedido.Cnpj);
        if (await _db.Fornecedores.AnyAsync(item => item.EmpresaId == empresaId && item.Cnpj == cnpj, cancellationToken))
            throw new RecusaApiException("CNPJ já cadastrado.", StatusCodes.Status409Conflict);

        var fornecedor = Fornecedor.Criar(
            empresaId,
            cnpj,
            pedido.Nome,
            pedido.Fantasia,
            pedido.InscricaoEstadual,
            pedido.Endereco,
            null,
            pedido.Bairro,
            pedido.Municipio,
            pedido.Uf,
            pedido.Cep,
            pedido.Telefone);
        _db.Fornecedores.Add(fornecedor);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(fornecedor);
    }

    public async Task<FornecedorGestao> AtualizarFornecedorAsync(Guid lojaId, Guid id, FornecedorGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var fornecedor = await _db.Fornecedores.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw new RecusaApiException("Fornecedor não encontrado.", StatusCodes.Status404NotFound);
        fornecedor.Atualizar(
            pedido.Nome,
            pedido.Fantasia,
            pedido.InscricaoEstadual,
            pedido.Endereco,
            pedido.Bairro,
            pedido.Municipio,
            pedido.Uf,
            pedido.Cep,
            pedido.Telefone);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(fornecedor);
    }

    public async Task<LogoGestao> ObterLogoAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var loja = await LojaAsync(lojaId, cancellationToken);
        return new LogoGestao { Logo = loja.Logo };
    }

    public async Task<LogoGestao> SalvarLogoAsync(Guid lojaId, LogoGestao pedido, CancellationToken cancellationToken)
    {
        var loja = await LojaAsync(lojaId, cancellationToken);
        loja.DefinirLogo(pedido.Logo);
        await _db.SaveChangesAsync(cancellationToken);
        return new LogoGestao { Logo = loja.Logo };
    }

    public async Task<FiscalGestao> ObterFiscalAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var empresa = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        return await MapearFiscalAsync(lojaId, empresa, cancellationToken);
    }

    public async Task<FiscalGestao> SalvarFiscalAsync(Guid lojaId, FiscalGestao pedido, CancellationToken cancellationToken)
    {
        var empresa = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        if (!await _db.CodigosCrt.AnyAsync(item => item.Codigo == pedido.Crt, cancellationToken))
            throw new DomainException("CRT inválido. Use 1, 2, 3 ou 4.");

        empresa.DefinirFiscal(pedido.Crt, pedido.AliquotaPis, pedido.AliquotaCofins);
        if (pedido.EanPadrao is 8 or 13)
        {
            var loja = await LojaAsync(lojaId, cancellationToken);
            loja.DefinirEanPadrao(pedido.EanPadrao);
        }

        if (pedido.GravarMarkup)
            empresa.DefinirMarkup(pedido.MarkupAtivo, pedido.Markup);

        await _db.SaveChangesAsync(cancellationToken);
        return await MapearFiscalAsync(lojaId, empresa, cancellationToken);
    }

    public async Task<EanGestao> ReservarEanAsync(Guid lojaId, int? tipo, CancellationToken cancellationToken)
    {
        var propria = _db.Database.CurrentTransaction is null;
        var transacao = propria ? await _db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var resultado = await ReservarEanNaSessaoAsync(lojaId, tipo, cancellationToken);
            if (transacao is not null)
                await transacao.CommitAsync(cancellationToken);
            return resultado;
        }
        finally
        {
            if (transacao is not null)
                await transacao.DisposeAsync();
        }
    }

    private async Task<Store> LojaAsync(Guid lojaId, CancellationToken cancellationToken)
        => await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId && item.DeletedAt == null, cancellationToken)
            ?? throw new RecusaApiException("Loja não encontrada.", StatusCodes.Status404NotFound);

    private async Task<Empresa> EmpresaDaLojaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        return await _db.Empresas.FirstAsync(item => item.Id == empresaId, cancellationToken);
    }

    private async Task<EanGestao> ReservarEanNaSessaoAsync(Guid lojaId, int? tipo, CancellationToken cancellationToken)
    {
        var loja = await LojaAsync(lojaId, cancellationToken);
        int escolhido;
        if (tipo is null)
            escolhido = loja.EanPadrao == GeradorEan.Ean8 ? GeradorEan.Ean8 : GeradorEan.Ean13;
        else if (GeradorEan.TipoAceito(tipo.Value))
            escolhido = tipo.Value;
        else
            throw new DomainException("O tipo de EAN deve ser 8 ou 13.");

        var empresa = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        var empresaId = empresa.Id;
        string codigo;
        while (true)
        {
            codigo = empresa.ReservarEan(escolhido);
            var ocupado = await _db.Products.AnyAsync(
                item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null && item.Barcode == codigo,
                cancellationToken);
            if (!ocupado)
                break;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new EanGestao { Codigo = codigo, Tipo = escolhido };
    }

    private async Task<FiscalGestao> MapearFiscalAsync(Guid lojaId, Empresa empresa, CancellationToken cancellationToken)
    {
        var loja = await LojaAsync(lojaId, cancellationToken);
        var crts = await _db.CodigosCrt.OrderBy(item => item.Codigo).ToListAsync(cancellationToken);
        var situacoes = await _db.SituacoesTributarias
            .Where(item => item.Crt == empresa.Crt)
            .OrderBy(item => item.Tipo)
            .ThenBy(item => item.Codigo)
            .ToListAsync(cancellationToken);
        return new FiscalGestao
        {
            Crt = empresa.Crt,
            AliquotaPis = empresa.AliquotaPis,
            AliquotaCofins = empresa.AliquotaCofins,
            EanPadrao = loja.EanPadrao == GeradorEan.Ean8 ? GeradorEan.Ean8 : GeradorEan.Ean13,
            MarkupAtivo = empresa.MarkupAtivo,
            Markup = empresa.Markup,
            Crts = crts.Select(item => new CrtGestao { Codigo = item.Codigo, Descricao = item.Descricao }).ToList(),
            Situacoes = situacoes.Select(item => new SituacaoGestao
            {
                Tipo = item.Tipo,
                Codigo = item.Codigo,
                Descricao = item.Descricao
            }).ToList()
        };
    }

    private async Task<ProdutoGestao> GravarProdutoAsync(Guid lojaId, Guid? id, ProdutoGestao pedido, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var categorias = pedido.CategoryIds ?? [];
        await ExigirCategoriasAsync(empresaId, categorias, cancellationToken);
        var sku = string.IsNullOrWhiteSpace(pedido.Sku) ? null : pedido.Sku.Trim().ToUpperInvariant();
        if (sku is not null)
            await RecusarSkuRepetidoAsync(empresaId, id ?? Guid.Empty, sku, cancellationToken);
        await RecusarBarcodeRepetidoAsync(empresaId, id ?? Guid.Empty, pedido.Barcode, cancellationToken);

        var quando = DateTime.UtcNow;
        Product produto;
        var novo = id is null;
        if (novo)
        {
            produto = Product.Create(
                pedido.Name,
                pedido.Sku,
                categorias,
                pedido.SalePrice,
                pedido.Barcode,
                pedido.CostPrice,
                0,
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
            if (!pedido.IsActive)
                produto.Update(
                    produto.Name,
                    produto.Sku,
                    categorias,
                    pedido.SalePrice,
                    produto.Barcode,
                    pedido.CostPrice,
                    produto.UnitOfMeasure,
                    false,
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
            _db.Products.Add(produto);
            MarcarEmpresa(produto, empresaId);
        }
        else
        {
            produto = await ProdutoAsync(empresaId, id!.Value, cancellationToken);
            produto.Update(
                pedido.Name,
                pedido.Sku,
                categorias,
                pedido.SalePrice,
                pedido.Barcode,
                pedido.CostPrice,
                pedido.UnitOfMeasure,
                pedido.IsActive,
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

        await CatalogoPosicao.GravarPrecoAsync(
            _db,
            produto.Id,
            lojaId,
            pedido.SalePrice,
            pedido.CostPrice,
            quando,
            espalharInicial: novo,
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var saldo = await _db.SaldosLoja.FirstOrDefaultAsync(item => item.ProductId == produto.Id && item.LojaId == lojaId, cancellationToken);
        var preco = await _db.PrecosLoja.FirstOrDefaultAsync(item => item.ProductId == produto.Id && item.LojaId == lojaId, cancellationToken);
        return Mapear(produto, preco, saldo);
    }

    private async Task ExigirProdutoAsync(Guid lojaId, Guid produtoId, CancellationToken cancellationToken)
        => await ProdutoAsync(await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken), produtoId, cancellationToken);

    private async Task<Category> CategoriaAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => await _db.Categories.FirstOrDefaultAsync(
            item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null,
            cancellationToken)
            ?? throw new RecusaApiException("Categoria não encontrada.", StatusCodes.Status404NotFound);

    private async Task<Product> ProdutoAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => await _db.Products
            .Include(item => item.Categories)
            .FirstOrDefaultAsync(
                item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null,
                cancellationToken)
            ?? throw new RecusaApiException("Produto não encontrado.", StatusCodes.Status404NotFound);

    private async Task<Cliente> ClienteAsync(Guid empresaId, Guid id, CancellationToken cancellationToken)
        => await _db.Clientes.FirstOrDefaultAsync(
            item => item.Id == id && EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null,
            cancellationToken)
            ?? throw new RecusaApiException("Cliente não encontrado.", StatusCodes.Status404NotFound);

    private async Task RecusarCategoriaRepetidaAsync(Guid empresaId, Guid id, string? nome, CancellationToken cancellationToken)
    {
        var limpo = (nome ?? string.Empty).Trim();
        if (limpo.Length == 0)
            return;

        var repetida = await _db.Categories.AnyAsync(
            item => item.Id != id && item.Name == limpo && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);
        if (repetida)
            throw new RecusaApiException("Categoria já cadastrada.", StatusCodes.Status409Conflict);
    }

    private async Task RecusarSkuRepetidoAsync(Guid empresaId, Guid id, string sku, CancellationToken cancellationToken)
    {
        var repetido = await _db.Products.AnyAsync(
            item => item.Id != id && item.Sku == sku && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);
        if (repetido)
            throw new RecusaApiException("SKU já cadastrado.", StatusCodes.Status409Conflict);
    }

    private async Task RecusarBarcodeRepetidoAsync(Guid empresaId, Guid id, string? barcode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return;

        var limpo = barcode.Trim();
        var repetido = await _db.Products.AnyAsync(
            item => item.Id != id && item.DeletedAt == null && item.Barcode == limpo && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);
        if (repetido)
            throw new RecusaApiException("Código de barras já cadastrado.", StatusCodes.Status409Conflict);
    }

    private async Task RecusarDocumentoRepetidoAsync(Guid empresaId, Guid id, string? documento, CancellationToken cancellationToken)
    {
        if (documento is null)
            return;

        var repetido = await _db.Clientes.AnyAsync(
            item => item.Id != id && item.Documento == documento && EF.Property<Guid>(item, "EmpresaId") == empresaId,
            cancellationToken);
        if (repetido)
            throw new RecusaApiException("Documento já cadastrado.", StatusCodes.Status409Conflict);
    }

    private async Task ExigirCategoriasAsync(Guid empresaId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var idsValidos = ids.Where(item => item != Guid.Empty).Distinct().ToArray();
        if (idsValidos.Length == 0)
            return;

        var existentes = await _db.Categories
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null && idsValidos.Contains(item.Id))
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        if (existentes.Count != idsValidos.Length)
            throw new RecusaApiException("Categoria não encontrada nesta loja.");
    }

    private static string ExigirCnpj(string? cnpj)
    {
        var digitos = Cnpj.Normalizar(cnpj);
        if (digitos is null || !Cnpj.Valido(digitos))
            throw new RecusaApiException("CNPJ do emitente é inválido.");
        return digitos;
    }

    private void MarcarEmpresa(object entidade, Guid empresaId)
        => _db.Entry(entidade).Property("EmpresaId").CurrentValue = empresaId;

    private static IQueryable<Category> FiltrarCategorias(IQueryable<Category> consulta, string? termo, string campo)
    {
        if (termo is null)
            return consulta;
        if (campo == "id")
            return FiltrarId(consulta, termo);
        if (campo != "nome")
            return consulta.Where(item => false);
        var padrao = ConsultaPagina.Contem(termo);
        return consulta.Where(item =>
            EF.Functions.Like(item.Name, padrao)
            || (item.Description != null && EF.Functions.Like(item.Description, padrao)));
    }

    private static IQueryable<Product> FiltrarProdutos(IQueryable<Product> consulta, string? termo, string campo)
    {
        if (termo is null)
            return consulta;
        if (campo == "id")
            return FiltrarId(consulta, termo);
        var padrao = ConsultaPagina.Contem(termo);
        if (campo == "produto")
            return consulta.Where(item => EF.Functions.Like(item.Name, padrao));
        if (campo == "sku")
            return consulta.Where(item => EF.Functions.Like(item.Sku, padrao));
        if (campo == "codigo")
            return consulta.Where(item => item.Barcode != null && EF.Functions.Like(item.Barcode, padrao));
        if (campo != "nome")
            return consulta.Where(item => false);
        return consulta.Where(item =>
            EF.Functions.Like(item.Name, padrao)
            || EF.Functions.Like(item.Sku, padrao)
            || (item.Barcode != null && EF.Functions.Like(item.Barcode, padrao)));
    }

    private static IQueryable<Cliente> FiltrarClientes(IQueryable<Cliente> consulta, string? termo, string campo)
    {
        if (termo is null)
            return consulta;
        if (campo == "id")
            return FiltrarId(consulta, termo);
        if (campo == "documento")
        {
            var digitos = Digitos(termo);
            return digitos.Length == 0
                ? consulta.Where(item => false)
                : consulta.Where(item => item.Documento != null && item.Documento.Contains(digitos));
        }

        var padrao = ConsultaPagina.Contem(termo);
        return consulta.Where(item => EF.Functions.Like(item.Nome, padrao));
    }

    private static IQueryable<Fornecedor> FiltrarFornecedores(IQueryable<Fornecedor> consulta, string? termo, string campo)
    {
        if (termo is null)
            return consulta;
        if (campo == "id")
            return FiltrarId(consulta, termo);
        if (campo == "documento")
        {
            var digitos = Digitos(termo);
            return digitos.Length == 0
                ? consulta.Where(item => false)
                : consulta.Where(item => item.Cnpj.Contains(digitos));
        }

        var padrao = ConsultaPagina.Contem(termo);
        return consulta.Where(item =>
            EF.Functions.Like(item.Nome, padrao)
            || (item.Fantasia != null && EF.Functions.Like(item.Fantasia, padrao)));
    }

    private static IQueryable<T> FiltrarId<T>(IQueryable<T> consulta, string termo)
        where T : class
    {
        if (Guid.TryParse(termo, out var id))
            return consulta.Where(item => EF.Property<Guid>(item, "Id") == id);
        var padrao = ConsultaPagina.Contem(termo);
        return consulta.Where(item => EF.Functions.Like(EF.Property<Guid>(item, "Id").ToString(), padrao));
    }

    private static string Digitos(string termo) => new(termo.Where(char.IsDigit).ToArray());

    private static PaginaGestao<TDestino> Copiar<TOrigem, TDestino>(PaginaGestao<TOrigem> origem, List<TDestino> itens) => new()
    {
        Itens = itens,
        Pagina = origem.Pagina,
        Tamanho = origem.Tamanho,
        Total = origem.Total
    };

    private static CategoriaGestao Mapear(Category categoria) => new()
    {
        Id = categoria.Id,
        Name = categoria.Name,
        Description = categoria.Description,
        SortOrder = categoria.SortOrder,
        IsActive = categoria.IsActive,
        IsDefault = categoria.IsDefault
    };

    private static ProdutoGestao Mapear(
        Product produto,
        PrecoLoja? preco,
        SaldoLoja? saldo,
        IReadOnlyDictionary<Guid, string>? categorias = null) => new()
    {
        Id = produto.Id,
        Name = produto.Name,
        Sku = produto.Sku,
        Barcode = produto.Barcode,
        CategoryIds = produto.CategoryIds.ToList(),
        CategoryNames = produto.CategoryIds
            .Select(id => categorias is not null && categorias.TryGetValue(id, out var nome) ? nome : null)
            .Where(nome => !string.IsNullOrWhiteSpace(nome))
            .Cast<string>()
            .ToList(),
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
        AliquotaIcms = produto.AliquotaIcms
    };

    private static ClienteGestao Mapear(Cliente cliente) => new()
    {
        Id = cliente.Id,
        Nome = cliente.Nome,
        Documento = cliente.Documento,
        Telefone = cliente.Telefone,
        TelefoneSecundario = cliente.TelefoneSecundario
    };

    private static FornecedorGestao Mapear(Fornecedor fornecedor) => new()
    {
        Id = fornecedor.Id,
        Cnpj = fornecedor.Cnpj,
        Nome = fornecedor.Nome,
        Fantasia = fornecedor.Fantasia,
        InscricaoEstadual = fornecedor.InscricaoEstadual,
        Endereco = fornecedor.Endereco,
        Bairro = fornecedor.Bairro,
        Municipio = fornecedor.Municipio,
        Uf = fornecedor.Uf,
        Cep = fornecedor.Cep,
        Telefone = fornecedor.Telefone
    };
}
