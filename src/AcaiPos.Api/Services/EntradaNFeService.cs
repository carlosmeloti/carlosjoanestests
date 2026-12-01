using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Domain.Fiscal;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class EntradaNFeService
{
    private readonly CentralDbContext _db;
    private readonly GestaoCadastroService _cadastro;

    public EntradaNFeService(CentralDbContext db, GestaoCadastroService cadastro)
    {
        _db = db;
        _cadastro = cadastro;
    }

    public async Task<PreviaEntradaResposta> PreviaAsync(Guid lojaId, string xml, CancellationToken cancellationToken)
    {
        var nota = Ler(xml);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var cnpjLoja = await CnpjDaLojaAsync(lojaId, cancellationToken);
        var destinatarioOk = string.Equals(nota.Destinatario.Documento, cnpjLoja, StringComparison.Ordinal);
        var recebida = await _db.EntradasNFe.FirstOrDefaultAsync(
            item => item.ChaveAtiva == nota.Chave && item.LojaId == lojaId,
            cancellationToken);
        var fornecedor = await _db.Fornecedores.FirstOrDefaultAsync(
            item => item.EmpresaId == empresaId && item.Cnpj == Cnpj.Normalizar(nota.Emitente.Documento),
            cancellationToken);
        var vinculos = fornecedor is null
            ? []
            : await _db.VinculosProdutoFornecedor.Where(item => item.FornecedorId == fornecedor.Id).ToListAsync(cancellationToken);
        var barras = nota.Itens.Select(item => item.CodigoBarras).Where(item => item is not null).Cast<string>().ToList();
        var porBarra = barras.Count == 0
            ? []
            : await _db.Products
                .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null && item.Barcode != null && barras.Contains(item.Barcode))
                .ToListAsync(cancellationToken);
        var ids = porBarra.Select(item => item.Id).Concat(vinculos.Select(item => item.ProductId)).Distinct().ToList();
        var precos = ids.Count == 0
            ? []
            : await _db.PrecosLoja.Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId)).ToListAsync(cancellationToken);
        var produtosVinculo = ids.Count == 0
            ? []
            : await _db.Products.Where(item => ids.Contains(item.Id) && item.DeletedAt == null).ToListAsync(cancellationToken);

        var vistos = new HashSet<string>(StringComparer.Ordinal);
        var itens = new List<ItemPreviaEntrada>();
        foreach (var item in nota.Itens)
        {
            var duplicado = !vistos.Add(item.Codigo);
            Product? produto = null;
            var situacao = "SemCadastro";
            if (!duplicado && item.CodigoBarras is not null)
            {
                produto = porBarra.FirstOrDefault(candidato => candidato.Barcode == item.CodigoBarras);
                if (produto is not null)
                    situacao = "Encontrado";
            }

            if (produto is null && !duplicado)
            {
                var vinculo = vinculos.FirstOrDefault(candidato => candidato.CodigoFornecedor == item.Codigo);
                produto = vinculo is null ? null : produtosVinculo.FirstOrDefault(candidato => candidato.Id == vinculo.ProductId);
                if (produto is not null)
                    situacao = "Vinculado";
            }

            if (duplicado)
                situacao = "Duplicado";

            var preco = produto is null ? null : precos.FirstOrDefault(candidato => candidato.ProductId == produto.Id);
            itens.Add(new ItemPreviaEntrada
            {
                Numero = item.Numero,
                Codigo = item.Codigo,
                Descricao = item.Descricao,
                CodigoBarras = item.CodigoBarras,
                Unidade = string.IsNullOrWhiteSpace(item.Unidade) ? "UN" : item.Unidade,
                Fracionado = item.Quantidade != decimal.Truncate(item.Quantidade) || !string.Equals(item.Unidade, "UN", StringComparison.OrdinalIgnoreCase),
                Quantidade = item.Quantidade,
                CustoUnitario = item.ValorUnitario,
                Ncm = item.Ncm,
                Cest = item.Cest,
                Origem = item.Origem,
                Situacao = situacao,
                Duplicado = duplicado,
                Receber = true,
                ProductId = produto?.Id,
                ProdutoNome = produto?.Name,
                PrecoVendaLoja = preco?.SalePrice,
                CustoLoja = preco?.CostPrice,
                Icms = Mapear(item.Icms),
                Ipi = Mapear(item.Ipi),
                Pis = Mapear(item.Pis),
                Cofins = Mapear(item.Cofins)
            });
        }

        var situacaoNota = !destinatarioOk ? "DestinatarioDiferente" : recebida is null ? "Aguardando" : "Recebida";
        return new PreviaEntradaResposta
        {
            EntradaId = recebida?.Id,
            Situacao = situacaoNota,
            Mensagem = situacaoNota switch
            {
                "DestinatarioDiferente" => "O destinatário da nota não é o CNPJ desta loja.",
                "Recebida" => "Esta nota já foi recebida.",
                _ => null
            },
            PodeConfirmar = destinatarioOk && recebida is null,
            PodeCancelar = destinatarioOk && recebida is not null,
            Chave = nota.Chave,
            Numero = nota.Numero,
            Serie = nota.Serie,
            Emissao = nota.Emissao,
            Total = nota.Total,
            EmitenteNome = nota.Emitente.Nome,
            EmitenteCnpj = nota.Emitente.Documento,
            FornecedorCadastrado = fornecedor is not null,
            Emitente = MapearEmitente(nota.Emitente),
            DestinatarioNome = nota.Destinatario.Nome,
            DestinatarioDocumento = nota.Destinatario.Documento,
            Itens = itens
        };
    }

    public async Task<IReadOnlyList<ProdutoBuscaEntrada>> BuscarProdutosAsync(
        Guid lojaId,
        string? termo,
        string? cnpjEmitente,
        CancellationToken cancellationToken)
    {
        var texto = (termo ?? string.Empty).Trim();
        if (texto.Length < 2)
            return [];

        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var produtos = await _db.Products
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null)
            .Where(item => item.Name.Contains(texto) || item.Sku.Contains(texto) || (item.Barcode != null && item.Barcode.Contains(texto)))
            .OrderBy(item => item.Name)
            .Take(20)
            .ToListAsync(cancellationToken);
        var ids = produtos.Select(item => item.Id).ToList();
        var precos = await _db.PrecosLoja.Where(item => item.LojaId == lojaId && ids.Contains(item.ProductId)).ToListAsync(cancellationToken);
        var cnpj = Cnpj.Normalizar(cnpjEmitente);
        var vinculos = cnpj is null
            ? []
            : await (
                from vinculo in _db.VinculosProdutoFornecedor
                join fornecedor in _db.Fornecedores on vinculo.FornecedorId equals fornecedor.Id
                where fornecedor.EmpresaId == empresaId && fornecedor.Cnpj == cnpj && ids.Contains(vinculo.ProductId)
                select vinculo).ToListAsync(cancellationToken);

        return produtos.Select(produto => new ProdutoBuscaEntrada
        {
            Id = produto.Id,
            Nome = produto.Name,
            Sku = produto.Sku,
            CodigoBarras = produto.Barcode,
            PrecoVenda = precos.FirstOrDefault(item => item.ProductId == produto.Id)?.SalePrice ?? 0,
            CodigoFornecedorVinculado = vinculos.FirstOrDefault(item => item.ProductId == produto.Id)?.CodigoFornecedor
        }).ToList();
    }

    public async Task<ConfirmacaoEntradaResposta> ConfirmarAsync(
        Guid lojaId,
        Guid? operadorId,
        ConfirmarEntradaPedido pedido,
        CancellationToken cancellationToken)
    {
        var nota = Ler(pedido.Xml);
        var empresaId = await EmpresaConsulta.DaLojaAsync(_db, lojaId, cancellationToken);
        var cnpjLoja = await CnpjDaLojaAsync(lojaId, cancellationToken);
        if (!string.Equals(nota.Destinatario.Documento, cnpjLoja, StringComparison.Ordinal))
            throw new RecusaApiException("O destinatário da nota não é o CNPJ desta loja.");
        if (await _db.EntradasNFe.AnyAsync(item => item.ChaveAtiva == nota.Chave, cancellationToken))
            throw new RecusaApiException("Esta nota já foi recebida.", StatusCodes.Status409Conflict);

        var decisoes = (pedido.Itens ?? []).ToDictionary(item => item.Numero);
        if (!nota.Itens.Any(item => decisoes.TryGetValue(item.Numero, out var decisao) && decisao.Receber))
            throw new RecusaApiException("Marque ao menos um item para receber.");

        var agora = DateTime.UtcNow;
        await using var transacao = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var fornecedor = await ObterFornecedorAsync(empresaId, nota.Emitente, cancellationToken);
            var entrada = EntradaNFe.Criar(
                lojaId,
                empresaId,
                fornecedor.Id,
                operadorId,
                nota.Chave,
                nota.Numero,
                nota.Serie,
                nota.Emissao,
                nota.Total,
                agora);
            _db.EntradasNFe.Add(entrada);
            var resolvidos = new Dictionary<string, Guid>(StringComparer.Ordinal);
            Category? categoriaPadrao = null;

            foreach (var item in nota.Itens)
            {
                decisoes.TryGetValue(item.Numero, out var decisao);
                var receber = decisao?.Receber == true;
                var productId = decisao?.ProductId is Guid id && id != Guid.Empty ? id : (Guid?)null;
                if (productId is null && resolvidos.TryGetValue(item.Codigo, out var anterior))
                    productId = anterior;

                Product? produto = null;
                var criado = false;
                if (productId is Guid existente)
                {
                    produto = await ProdutoDaEmpresaAsync(empresaId, existente, cancellationToken);
                }
                else if (receber)
                {
                    categoriaPadrao ??= await CategoriaPadraoAsync(empresaId, cancellationToken);
                    if (pedido.GerarEanSemGtin
                        && decisao is not null
                        && string.IsNullOrWhiteSpace(decisao.CodigoBarras)
                        && string.IsNullOrWhiteSpace(item.CodigoBarras))
                    {
                        var gerado = await _cadastro.ReservarEanAsync(lojaId, null, cancellationToken);
                        decisao.CodigoBarras = gerado.Codigo;
                    }

                    produto = await CriarProdutoAsync(empresaId, lojaId, item, decisao, categoriaPadrao, agora, cancellationToken);
                    criado = true;
                }

                if (produto is null)
                    continue;

                resolvidos[item.Codigo] = produto.Id;
                await GravarVinculoAsync(fornecedor.Id, item.Codigo, produto.Id, cancellationToken);
                if (!receber)
                    continue;

                var quantidade = decimal.Round(decisao?.Quantidade > 0 ? decisao.Quantidade : item.Quantidade, 3);
                var custo = decimal.Round(decisao?.CustoUnitario > 0 ? decisao.CustoUnitario : item.ValorUnitario, 2);
                var (atualizouPreco, atualizouCusto, precoAnterior, custoAnterior) = await AplicarPrecoAsync(
                    produto,
                    lojaId,
                    criado,
                    decisao,
                    custo,
                    agora,
                    cancellationToken);
                await SomarSaldoAsync(produto.Id, lojaId, quantidade, agora, cancellationToken);
                entrada.AdicionarItem(
                    item.Numero,
                    item.Codigo,
                    item.Descricao,
                    produto.Id,
                    quantidade,
                    custo,
                    criado,
                    atualizouPreco,
                    atualizouCusto,
                    precoAnterior,
                    custoAnterior);
            }

            if (entrada.Itens.Count == 0)
                throw new RecusaApiException("Nenhum item foi recebido.");

            await _db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
            return new ConfirmacaoEntradaResposta
            {
                EntradaId = entrada.Id,
                Mensagem = $"Nota {nota.Numero} recebida."
            };
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("ChaveAtiva", StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new RecusaApiException("Esta nota já foi recebida.", StatusCodes.Status409Conflict);
        }
        catch (DomainException ex)
        {
            throw new RecusaApiException(ex.Message);
        }
    }

    public async Task CancelarAsync(Guid lojaId, Guid entradaId, CancellationToken cancellationToken)
    {
        var entrada = await _db.EntradasNFe.Include(item => item.Itens).FirstOrDefaultAsync(item => item.Id == entradaId, cancellationToken)
            ?? throw new RecusaApiException("Recebimento não encontrado.", StatusCodes.Status404NotFound);
        if (entrada.LojaId != lojaId)
            throw new RecusaApiException("Recebimento de outra loja.", StatusCodes.Status404NotFound);
        if (entrada.Situacao != SituacaoEntradaNFe.Recebida)
            throw new RecusaApiException("Este recebimento já foi cancelado.");

        var agora = DateTime.UtcNow;
        await using var transacao = await _db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var item in entrada.Itens)
        {
            await SomarSaldoAsync(item.ProductId, lojaId, -item.Quantidade, agora, cancellationToken);
            if (item.ProdutoCriado && !await TemMovimentoPosteriorAsync(item.ProductId, entrada.Id, lojaId, cancellationToken))
            {
                var produto = await _db.Products.FirstOrDefaultAsync(candidato => candidato.Id == item.ProductId, cancellationToken);
                if (produto is not null && produto.DeletedAt is null)
                {
                    produto.LiberarReferencia();
                    produto.SoftDelete();
                }
                var vinculos = await _db.VinculosProdutoFornecedor
                    .Where(vinculo => vinculo.FornecedorId == entrada.FornecedorId && vinculo.ProductId == item.ProductId && vinculo.CodigoFornecedor == item.CodigoFornecedor)
                    .ToListAsync(cancellationToken);
                _db.VinculosProdutoFornecedor.RemoveRange(vinculos);
            }
            else
            {
                await RestaurarPrecoAsync(item, lojaId, agora, cancellationToken);
            }
        }

        entrada.Estornar(agora);
        await _db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
    }

    private async Task<Fornecedor> ObterFornecedorAsync(Guid empresaId, ParticipanteNota emitente, CancellationToken cancellationToken)
    {
        var cnpj = Cnpj.Normalizar(emitente.Documento);
        var atual = cnpj is null
            ? null
            : await _db.Fornecedores.FirstOrDefaultAsync(item => item.EmpresaId == empresaId && item.Cnpj == cnpj, cancellationToken);
        if (atual is not null)
            return atual;

        var criado = Fornecedor.Criar(
            empresaId,
            emitente.Documento,
            emitente.Nome,
            emitente.Fantasia,
            emitente.InscricaoEstadual,
            emitente.Logradouro,
            emitente.Numero,
            emitente.Bairro,
            emitente.Municipio,
            emitente.Uf,
            emitente.Cep,
            emitente.Telefone);
        _db.Fornecedores.Add(criado);
        return criado;
    }

    private async Task<Product> ProdutoDaEmpresaAsync(Guid empresaId, Guid productId, CancellationToken cancellationToken)
    {
        var produto = await _db.Products.FirstOrDefaultAsync(
            item => item.Id == productId && EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null,
            cancellationToken);
        return produto ?? throw new RecusaApiException("O produto vinculado não está no cadastro da empresa.");
    }

    private async Task<Category> CategoriaPadraoAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        var categoria = await _db.Categories.FirstOrDefaultAsync(
            item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsDefault && item.IsActive && item.DeletedAt == null,
            cancellationToken);
        return categoria ?? throw new RecusaApiException("Cadastre uma categoria padrão antes de importar a nota.");
    }

    private async Task<Product> CriarProdutoAsync(
        Guid empresaId,
        Guid lojaId,
        ItemNotaFiscal item,
        ItemConfirmacaoEntrada? decisao,
        Category categoria,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        var nome = Cortar(string.IsNullOrWhiteSpace(decisao?.Nome) ? item.Descricao : decisao.Nome, 120);
        var unidade = string.IsNullOrWhiteSpace(decisao?.Unidade) ? item.Unidade : decisao.Unidade;
        if (string.IsNullOrWhiteSpace(unidade))
            unidade = "UN";
        var referencia = string.IsNullOrWhiteSpace(decisao?.Referencia) ? item.Codigo : decisao.Referencia.Trim();
        var sku = referencia.Length <= 40 ? referencia.ToUpperInvariant() : referencia[..40].ToUpperInvariant();
        if (await _db.Products.AnyAsync(
                candidato => EF.Property<Guid>(candidato, "EmpresaId") == empresaId && candidato.DeletedAt == null && candidato.Sku == sku,
                cancellationToken))
            throw new RecusaApiException($"Item {item.Numero}: a referência {sku} já está em outro produto.");

        var barras = string.IsNullOrWhiteSpace(decisao?.CodigoBarras) ? item.CodigoBarras : decisao.CodigoBarras.Trim();
        if (barras is not null && await _db.Products.AnyAsync(
                candidato => EF.Property<Guid>(candidato, "EmpresaId") == empresaId && candidato.DeletedAt == null && candidato.Barcode == barras,
                cancellationToken))
            throw new RecusaApiException($"Item {item.Numero}: o código de barras já pertence a outro produto. Vincule esse produto.");

        var preco = decisao?.PrecoVenda ?? 0;
        if (preco <= 0)
            throw new RecusaApiException($"Item {item.Numero}: informe o preço de venda.");

        var custo = decisao?.AtualizarCusto == false ? (decimal?)null : decimal.Round(decisao?.CustoUnitario > 0 ? decisao.CustoUnitario : item.ValorUnitario, 2);
        var ncm = string.IsNullOrWhiteSpace(decisao?.Ncm) ? item.Ncm : decisao.Ncm;
        var cest = string.IsNullOrWhiteSpace(decisao?.Cest) ? item.Cest : decisao.Cest;
        var origem = decisao?.Origem ?? item.Origem;
        Product produto;
        try
        {
            produto = Product.Create(nome, sku, [categoria.Id], preco, barras, custo, 0, unidade, ncm, "5102", origem, "102", cest);
        }
        catch (DomainException ex)
        {
            throw new RecusaApiException($"Item {item.Numero}: {ex.Message}");
        }

        produto.AplicarTrilhaCentral(agora, null);
        _db.Products.Add(produto);
        _db.Entry(produto).Property("EmpresaId").CurrentValue = empresaId;
        await CatalogoPosicao.GravarAsync(_db, produto.Id, lojaId, preco, custo, 0, agora, espalharPreco: true, cancellationToken);
        return produto;
    }

    private async Task<(bool Preco, bool Custo, decimal? PrecoAnterior, decimal? CustoAnterior)> AplicarPrecoAsync(
        Product produto,
        Guid lojaId,
        bool criado,
        ItemConfirmacaoEntrada? decisao,
        decimal custo,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        if (criado)
            return (true, decisao?.AtualizarCusto != false, null, null);

        var atualizarPreco = decisao?.AtualizarPreco == true;
        var atualizarCusto = decisao?.AtualizarCusto == true;
        if (!atualizarPreco && !atualizarCusto)
            return (false, false, null, null);

        var preco = await _db.PrecosLoja.FirstOrDefaultAsync(item => item.ProductId == produto.Id && item.LojaId == lojaId, cancellationToken);
        if (preco is null && !atualizarPreco)
            throw new RecusaApiException($"Item {decisao?.Numero}: o produto não tem preço nesta loja.");
        var precoAnterior = preco?.SalePrice;
        var custoAnterior = preco?.CostPrice;
        var venda = atualizarPreco ? decisao?.PrecoVenda ?? 0 : preco!.SalePrice;
        if (venda <= 0)
            throw new RecusaApiException($"Item {decisao?.Numero}: informe o preço de venda.");
        var custoNovo = atualizarCusto ? custo : preco?.CostPrice;
        if (preco is null)
            await CatalogoPosicao.DefinirPrecoAsync(_db, produto.Id, lojaId, venda, custoNovo, agora, forcar: true, cancellationToken);
        else
            preco.Definir(venda, custoNovo, agora);
        return (atualizarPreco, atualizarCusto, atualizarPreco ? precoAnterior : null, atualizarCusto ? custoAnterior : null);
    }

    private async Task GravarVinculoAsync(Guid fornecedorId, string codigo, Guid productId, CancellationToken cancellationToken)
    {
        var atual = await _db.VinculosProdutoFornecedor.FirstOrDefaultAsync(
            item => item.FornecedorId == fornecedorId && item.CodigoFornecedor == codigo,
            cancellationToken);
        if (atual is null)
            _db.VinculosProdutoFornecedor.Add(VinculoProdutoFornecedor.Criar(fornecedorId, codigo, productId));
        else
            atual.Apontar(productId);
    }

    private async Task SomarSaldoAsync(Guid productId, Guid lojaId, decimal delta, DateTime quando, CancellationToken cancellationToken)
    {
        if (delta == 0)
            return;
        var saldo = _db.SaldosLoja.Local.FirstOrDefault(item => item.ProductId == productId && item.LojaId == lojaId)
            ?? await _db.SaldosLoja.FirstOrDefaultAsync(item => item.ProductId == productId && item.LojaId == lojaId, cancellationToken);
        if (saldo is null)
        {
            saldo = SaldoLoja.Criar(productId, lojaId, 0, quando);
            _db.SaldosLoja.Add(saldo);
        }

        saldo.Somar(delta, quando);
    }

    private async Task<bool> TemMovimentoPosteriorAsync(Guid productId, Guid entradaId, Guid lojaId, CancellationToken cancellationToken)
    {
        if (await _db.SaleItems.AnyAsync(item => item.ProductId == productId, cancellationToken))
            return true;
        if (await _db.StockMovements.AnyAsync(item => item.ProductId == productId && item.DeletedAt == null, cancellationToken))
            return true;
        if (await _db.SaldosLoja.AnyAsync(item => item.ProductId == productId && item.LojaId != lojaId && item.Quantity != 0, cancellationToken))
            return true;
        return await _db.ItensEntradaNFe.AnyAsync(
            item => item.ProductId == productId
                && item.EntradaId != entradaId
                && _db.EntradasNFe.Any(entrada => entrada.Id == item.EntradaId && entrada.Situacao == SituacaoEntradaNFe.Recebida),
            cancellationToken);
    }

    private async Task RestaurarPrecoAsync(ItemEntradaNFe item, Guid lojaId, DateTime agora, CancellationToken cancellationToken)
    {
        if (!item.AtualizouPreco && !item.AtualizouCusto)
            return;
        var preco = await _db.PrecosLoja.FirstOrDefaultAsync(candidato => candidato.ProductId == item.ProductId && candidato.LojaId == lojaId, cancellationToken);
        if (preco is null)
            return;
        var venda = item.AtualizouPreco && item.PrecoAnterior is decimal anterior && anterior > 0 ? anterior : preco.SalePrice;
        var custo = item.AtualizouCusto ? item.CustoAnterior : preco.CostPrice;
        preco.Definir(venda, custo, agora);
    }

    private async Task<string> CnpjDaLojaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var loja = await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new RecusaApiException("Loja não encontrada.");
        var cnpj = _db.Entry(loja).Property<string?>("Cnpj").CurrentValue;
        if (string.IsNullOrWhiteSpace(cnpj))
            throw new RecusaApiException("A loja ainda não tem CNPJ. O Contador precisa vinculá-lo antes da entrada.");
        return cnpj;
    }

    private static NotaFiscalCompra Ler(string xml)
    {
        try
        {
            return LeitorNFe.Ler(xml);
        }
        catch (DomainException ex)
        {
            throw new RecusaApiException(ex.Message);
        }
    }

    private static EmitentePreviaEntrada MapearEmitente(ParticipanteNota emitente)
        => new()
        {
            Documento = emitente.Documento,
            Nome = emitente.Nome,
            Fantasia = emitente.Fantasia,
            InscricaoEstadual = emitente.InscricaoEstadual,
            InscricaoEstadualSt = emitente.InscricaoEstadualSt,
            InscricaoMunicipal = emitente.InscricaoMunicipal,
            Cnae = emitente.Cnae,
            Crt = emitente.Crt,
            Logradouro = emitente.Logradouro,
            Numero = emitente.Numero,
            Complemento = emitente.Complemento,
            Bairro = emitente.Bairro,
            CodigoMunicipio = emitente.CodigoMunicipio,
            Municipio = emitente.Municipio,
            Uf = emitente.Uf,
            Cep = emitente.Cep,
            CodigoPais = emitente.CodigoPais,
            Pais = emitente.Pais,
            Telefone = emitente.Telefone
        };

    private static ImpostoPreviaEntrada Mapear(ImpostoNota imposto)
        => new() { Cst = imposto.Cst, Base = imposto.Base, Aliquota = imposto.Aliquota, Valor = imposto.Valor };

    private static string Cortar(string texto, int limite)
    {
        var limpo = (texto ?? string.Empty).Trim();
        return limpo.Length <= limite ? limpo : limpo[..limite];
    }
}
