using System.Globalization;
using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.WhatsApp;

public sealed class WhatsAppServico
{
    private readonly CentralDbContext _db;
    private readonly ICobrancaPix _pix;
    private readonly IWhatsAppEnvio _envio;

    public WhatsAppServico(CentralDbContext db, ICobrancaPix pix, IWhatsAppEnvio envio)
    {
        _db = db;
        _pix = pix;
        _envio = envio;
    }

    public async Task<CardapioDados> DadosAsync(Guid lojaId, string? waToken, CancellationToken cancellationToken)
    {
        var loja = await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new DomainException("Loja não encontrada.");
        var empresaId = _db.Entry(loja).Property<Guid>("EmpresaId").CurrentValue;
        var categorias = await _db.Categories
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsActive && item.DeletedAt == null)
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);
        var produtos = await _db.Products
            .Include(item => item.Categories)
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsActive && item.DeletedAt == null)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        var precos = await _db.PrecosLoja
            .Where(item => item.LojaId == lojaId)
            .ToDictionaryAsync(item => item.ProductId, item => item.SalePrice, cancellationToken);
        produtos = produtos.Where(item => precos.ContainsKey(item.Id)).ToList();
        var formas = await FormasAsync(lojaId, cancellationToken);
        string? telefone = null;
        if (!string.IsNullOrWhiteSpace(waToken))
        {
            var sessao = await _db.SessoesWhatsApp.FirstOrDefaultAsync(
                item => item.LojaId == lojaId && item.TokenLink == waToken,
                cancellationToken);
            telefone = sessao?.WaId;
        }

        return new CardapioDados
        {
            Loja = loja.Name,
            Telefone = telefone,
            Categorias = categorias.Select(item => new CardapioCategoria { Id = item.Id, Nome = item.Name }).ToList(),
            Produtos = produtos.Select(item => new CardapioProduto
            {
                Id = item.Id,
                Nome = item.Name,
                Sku = item.Sku,
                Preco = precos[item.Id],
                Categorias = item.Categories.Select(vinculo => vinculo.CategoryId).ToList()
            }).ToList(),
            Formas = formas
        };
    }

    public async Task<PedidoAberto> RegistrarAsync(Guid lojaId, PedidoCardapio pedido, CancellationToken cancellationToken)
    {
        var externo = string.IsNullOrWhiteSpace(pedido.IdExterno) ? Guid.NewGuid().ToString("N") : pedido.IdExterno.Trim();
        var existente = await _db.PedidosCanal.Include(item => item.Itens)
            .FirstOrDefaultAsync(item => item.LojaId == lojaId && item.IdExterno == externo, cancellationToken);
        if (existente is not null)
        {
            await ExpirarAsync(existente, cancellationToken);
            return Aberto(existente);
        }

        if (pedido.Itens.Count == 0)
            throw new DomainException("Pedido exige itens.");
        if (!Enum.IsDefined(pedido.TipoEntrega))
            throw new DomainException("Tipo de entrega é inválido.");
        if (string.IsNullOrWhiteSpace(pedido.Nome))
            throw new DomainException("Nome é obrigatório.");
        var telefone = Digitos(pedido.Telefone);
        if (!string.IsNullOrWhiteSpace(pedido.WaToken))
        {
            var sessao = await _db.SessoesWhatsApp.FirstOrDefaultAsync(
                item => item.LojaId == lojaId && item.TokenLink == pedido.WaToken,
                cancellationToken);
            if (sessao is not null)
                telefone = Digitos(sessao.WaId);
        }

        if (telefone.Length < 8)
            throw new DomainException("Telefone é obrigatório.");
        if (pedido.TipoEntrega == TipoEntregaPedido.Entrega && string.IsNullOrWhiteSpace(pedido.Endereco))
            throw new DomainException("Entrega exige endereço.");

        var empresaId = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        var forma = await _db.FormasPagamento.FirstOrDefaultAsync(
            item => item.Id == pedido.FormaPagamentoId && EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsEnable && item.DeletedAt == null,
            cancellationToken) ?? throw new DomainException("Forma de pagamento indisponível.");
        var codigo = Codigo(forma.CodigoTpag);
        var ehPix = codigo == "17";
        var momento = ehPix ? pedido.MomentoPix : MomentoPix.Nenhum;
        if (ehPix && forma.CalculaTroco)
            throw new DomainException("A forma PIX não pode calcular troco.");
        if (ehPix && momento is not (MomentoPix.Agora or MomentoPix.NoAto))
            throw new DomainException("Escolha PIX agora ou no ato.");

        var produtos = await _db.Products
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsActive && item.DeletedAt == null)
            .ToListAsync(cancellationToken);
        var precos = await _db.PrecosLoja
            .Where(item => item.LojaId == lojaId)
            .ToDictionaryAsync(item => item.ProductId, item => item.SalePrice, cancellationToken);
        var itens = new List<ItemPedidoCanal>();
        foreach (var linha in pedido.Itens)
        {
            var produto = produtos.FirstOrDefault(item => item.Id == linha.ProductId)
                ?? throw new DomainException("Produto indisponível.");
            if (linha.Quantity <= 0)
                throw new DomainException("Quantidade deve ser maior que zero.");
            itens.Add(new ItemPedidoCanal
            {
                Id = Guid.NewGuid(),
                ProductId = produto.Id,
                ProductName = produto.Name,
                ProductSku = produto.Sku,
                Quantity = linha.Quantity,
                UnitPrice = precos.TryGetValue(produto.Id, out var preco) ? preco : throw new DomainException("Produto indisponível."),
                Observacao = Cortar(linha.Observacao, 240)
            });
        }

        var cliente = await AcharClienteAsync(lojaId, telefone, cancellationToken);
        var id = Guid.NewGuid();
        var agora = DateTime.UtcNow;
        var gravado = new PedidoCanal
        {
            Id = id,
            LojaId = lojaId,
            IdExterno = externo.Length > 80 ? externo[..80] : externo,
            Numero = Pedido.NumeroDe(id),
            WaId = string.IsNullOrWhiteSpace(pedido.WaId) ? null : Digitos(pedido.WaId),
            TokenPagina = Guid.NewGuid().ToString("N"),
            ClienteId = cliente?.Id,
            ClienteNome = Cortar(cliente?.Nome ?? pedido.Nome, 120),
            Telefone = telefone.Length > 15 ? telefone[^15..] : telefone,
            TipoEntrega = (int)pedido.TipoEntrega,
            Endereco = Cortar(pedido.Endereco, 240),
            Observacao = Cortar(pedido.Observacao, 400),
            FormaPagamentoId = forma.Id,
            FormaPagamentoDescricao = forma.Descricao,
            MomentoPix = (int)momento,
            LevaMaquineta = pedido.TipoEntrega == TipoEntregaPedido.Entrega && codigo is "03" or "04",
            Subtotal = decimal.Round(itens.Sum(item => item.Quantity * item.UnitPrice), 2),
            Total = decimal.Round(itens.Sum(item => item.Quantity * item.UnitPrice), 2),
            CriadoEm = agora,
            UpdatedAt = agora,
            Itens = itens
        };
        foreach (var item in itens)
            item.PedidoId = gravado.Id;
        if (momento == MomentoPix.Agora)
            await CobrarAsync(gravado, cancellationToken);

        _db.PedidosCanal.Add(gravado);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            var repetido = await _db.PedidosCanal.Include(item => item.Itens)
                .FirstAsync(item => item.LojaId == lojaId && item.IdExterno == gravado.IdExterno, cancellationToken);
            return Aberto(repetido);
        }

        if (gravado.WaId is not null)
            await AvisarPedidoAsync(gravado, cancellationToken);
        return Aberto(gravado);
    }

    public async Task<PedidoAberto> ConsultarAsync(Guid id, string token, CancellationToken cancellationToken)
    {
        var pedido = await ExigirTokenAsync(id, token, cancellationToken);
        await ExpirarAsync(pedido, cancellationToken);
        return Aberto(pedido);
    }

    public async Task<PedidoAberto> NovaCobrancaAsync(Guid id, string token, CancellationToken cancellationToken)
    {
        var pedido = await ExigirTokenAsync(id, token, cancellationToken);
        await ExpirarAsync(pedido, cancellationToken);
        if (pedido.MomentoPix == (int)MomentoPix.Nenhum)
            throw new DomainException("Esta forma não gera PIX.");
        if (pedido.CobrancaPix == (int)EstadoCobrancaPix.Recebido)
            return Aberto(pedido);
        if (pedido.CobrancaPix == (int)EstadoCobrancaPix.Aguardando)
            return Aberto(pedido);
        await CobrarAsync(pedido, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        if (pedido.WaId is not null)
            await AvisarPedidoAsync(pedido, cancellationToken);
        return Aberto(pedido);
    }

    public async Task<byte[]?> QrAsync(Guid id, string token, CancellationToken cancellationToken)
    {
        var pedido = await ExigirTokenAsync(id, token, cancellationToken);
        await ExpirarAsync(pedido, cancellationToken);
        return string.IsNullOrWhiteSpace(pedido.PayloadPix) || pedido.CobrancaPix != (int)EstadoCobrancaPix.Aguardando
            ? null
            : QrImagem.Png(pedido.PayloadPix);
    }

    public async Task<LoteWhatsApp> ListarParaHubAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var pedidos = await _db.PedidosCanal.Include(item => item.Itens)
            .Where(item => item.LojaId == lojaId && (item.DistribuidoEm == null || item.VersaoCobranca > item.VersaoDistribuida))
            .OrderBy(item => item.CriadoEm)
            .ToListAsync(cancellationToken);
        foreach (var pedido in pedidos)
            await ExpirarAsync(pedido, cancellationToken);
        return new LoteWhatsApp
        {
            Pedidos = pedidos.Select(item => new PedidoWhatsAppLinha
            {
                VersaoCobranca = item.VersaoCobranca,
                Pedido = ParaRemoto(item)
            }).ToList()
        };
    }

    public async Task AcusarAsync(Guid lojaId, Guid id, int versao, CancellationToken cancellationToken)
    {
        var pedido = await _db.PedidosCanal.FirstOrDefaultAsync(item => item.Id == id && item.LojaId == lojaId, cancellationToken)
            ?? throw new DomainException("Pedido não encontrado.");
        if (versao > pedido.VersaoDistribuida)
            pedido.VersaoDistribuida = Math.Min(versao, pedido.VersaoCobranca);
        pedido.DistribuidoEm ??= DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AplicarStatusAsync(Guid lojaId, Guid id, StatusPedido status, CancellationToken cancellationToken)
    {
        var pedido = await _db.PedidosCanal.Include(item => item.Itens)
            .FirstOrDefaultAsync(item => item.Id == id && item.LojaId == lojaId, cancellationToken)
            ?? throw new DomainException("Pedido não encontrado.");
        if (pedido.StatusEspelho == (int)status)
            return;

        pedido.StatusEspelho = (int)status;
        pedido.UpdatedAt = DateTime.UtcNow;
        var disparar = pedido.MomentoPix == (int)MomentoPix.NoAto
            && pedido.CobrancaPix is (int)EstadoCobrancaPix.SemCobranca or (int)EstadoCobrancaPix.Expirado
            && ((pedido.TipoEntrega == (int)TipoEntregaPedido.Retirada && status == StatusPedido.Pronto)
                || (pedido.TipoEntrega == (int)TipoEntregaPedido.Entrega && status == StatusPedido.SaiuParaEntrega));
        if (disparar)
            await CobrarAsync(pedido, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        if (pedido.WaId is null)
            return;
        if (disparar)
            await AvisarPedidoAsync(pedido, cancellationToken);
        else
            await EnviarAsync(pedido.LojaId, pedido.WaId, TextoStatus(pedido.Numero, status), null, cancellationToken);
    }

    public async Task ReceberPixAsync(string? segredo, string corpo, CancellationToken cancellationToken)
    {
        if (!_pix.AssinaturaConfere(segredo))
            throw new DomainException("Webhook do PIX recusado.");
        var aviso = _pix.LerAviso(corpo);
        if (aviso is null || !aviso.Concluida)
            return;
        var pedido = await _db.PedidosCanal.FirstOrDefaultAsync(item => item.ReferenciaPix == aviso.Txid, cancellationToken);
        if (pedido is null || pedido.CobrancaPix == (int)EstadoCobrancaPix.Recebido)
            return;
        if (decimal.Round(aviso.Valor, 2) != decimal.Round(pedido.Total, 2))
            return;
        pedido.CobrancaPix = (int)EstadoCobrancaPix.Recebido;
        pedido.VersaoCobranca++;
        pedido.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        if (pedido.WaId is not null)
            await EnviarAsync(pedido.LojaId, pedido.WaId, $"PIX recebido. Pedido {pedido.Numero} segue na fila.", null, cancellationToken);
    }

    public async Task VincularNumeroAsync(string phoneNumberId, Guid lojaId, string? display, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(phoneNumberId))
            throw new DomainException("Número do WhatsApp é obrigatório.");
        if (await _db.Stores.AllAsync(item => item.Id != lojaId, cancellationToken))
            throw new DomainException("Loja não encontrada.");
        var numero = await _db.NumerosWhatsApp.FirstOrDefaultAsync(item => item.PhoneNumberId == phoneNumberId, cancellationToken);
        if (numero is null)
        {
            numero = new NumeroWhatsApp { PhoneNumberId = phoneNumberId.Trim() };
            _db.NumerosWhatsApp.Add(numero);
        }

        numero.LojaId = lojaId;
        numero.DisplayNumber = Cortar(display, 20);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public bool WebhookConfere(string? modo, string? token, string verifyToken)
        => string.Equals(modo, "subscribe", StringComparison.Ordinal) && !string.IsNullOrEmpty(verifyToken) && string.Equals(token, verifyToken, StringComparison.Ordinal);

    public async Task ReceberMensagemAsync(string corpo, string baseUrl, CancellationToken cancellationToken)
    {
        using var documento = JsonDocument.Parse(corpo);
        if (!documento.RootElement.TryGetProperty("entry", out var entradas))
            return;
        foreach (var entrada in entradas.EnumerateArray())
        {
            if (!entrada.TryGetProperty("changes", out var mudancas))
                continue;
            foreach (var mudanca in mudancas.EnumerateArray())
            {
                if (!mudanca.TryGetProperty("value", out var valor))
                    continue;
                var phoneId = valor.TryGetProperty("metadata", out var meta) && meta.TryGetProperty("phone_number_id", out var idNumero)
                    ? idNumero.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(phoneId) || !valor.TryGetProperty("messages", out var mensagens))
                    continue;
                var numero = await _db.NumerosWhatsApp.FirstOrDefaultAsync(item => item.PhoneNumberId == phoneId, cancellationToken);
                if (numero is null)
                    continue;
                foreach (var mensagem in mensagens.EnumerateArray())
                {
                    var messageId = mensagem.TryGetProperty("id", out var mid) ? mid.GetString() : null;
                    var wa = mensagem.TryGetProperty("from", out var from) ? from.GetString() : null;
                    var texto = mensagem.TryGetProperty("text", out var text) && text.TryGetProperty("body", out var body)
                        ? body.GetString()
                        : null;
                    if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(wa))
                        continue;
                    if (await _db.MensagensWhatsApp.AnyAsync(item => item.MessageId == messageId, cancellationToken))
                        continue;
                    _db.MensagensWhatsApp.Add(new MensagemWhatsApp
                    {
                        Id = Guid.NewGuid(),
                        LojaId = numero.LojaId,
                        MessageId = messageId,
                        WaId = Digitos(wa),
                        Conteudo = Cortar(texto, 2000) ?? "",
                        CriadoEm = DateTime.UtcNow
                    });
                    await _db.SaveChangesAsync(cancellationToken);
                    if (string.IsNullOrWhiteSpace(texto))
                    {
                        await EnviarAsync(numero.LojaId, Digitos(wa), "Envie uma mensagem de texto. 1 para o cardápio, 2 para pedir por aqui.", null, cancellationToken);
                        continue;
                    }

                    var robo = new WhatsAppRobo(this);
                    var respostas = await robo.TratarAsync(numero.LojaId, Digitos(wa), texto.Trim(), baseUrl, cancellationToken);
                    foreach (var resposta in respostas)
                        await EnviarAsync(numero.LojaId, Digitos(wa), resposta, null, cancellationToken);
                }
            }
        }
    }

    internal async Task<IReadOnlyList<CardapioCategoria>> CategoriasDaLojaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var dados = await DadosAsync(lojaId, null, cancellationToken);
        return dados.Categorias;
    }

    internal async Task<IReadOnlyList<CardapioProduto>> ProdutosDaCategoriaAsync(Guid lojaId, Guid categoriaId, CancellationToken cancellationToken)
    {
        var dados = await DadosAsync(lojaId, null, cancellationToken);
        return dados.Produtos.Where(item => item.Categorias.Contains(categoriaId)).ToList();
    }

    internal async Task<IReadOnlyList<CardapioForma>> FormasDaLojaAsync(Guid lojaId, CancellationToken cancellationToken)
        => await FormasAsync(lojaId, cancellationToken);

    internal async Task<SessaoWhatsApp> SessaoAsync(Guid lojaId, string waId, CancellationToken cancellationToken)
    {
        var sessao = await _db.SessoesWhatsApp.FirstOrDefaultAsync(item => item.LojaId == lojaId && item.WaId == waId, cancellationToken);
        if (sessao is not null)
            return sessao;
        sessao = new SessaoWhatsApp
        {
            Id = Guid.NewGuid(),
            LojaId = lojaId,
            WaId = waId,
            Estado = "inicio",
            Rascunho = "{}",
            TokenLink = Guid.NewGuid().ToString("N"),
            UpdatedAt = DateTime.UtcNow
        };
        _db.SessoesWhatsApp.Add(sessao);
        await _db.SaveChangesAsync(cancellationToken);
        return sessao;
    }

    internal async Task SalvarSessaoAsync(SessaoWhatsApp sessao, CancellationToken cancellationToken)
    {
        sessao.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<CardapioForma>> FormasAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        var formas = await _db.FormasPagamento
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.IsEnable && item.DeletedAt == null)
            .OrderBy(item => item.Ordem)
            .ThenBy(item => item.Descricao)
            .ToListAsync(cancellationToken);
        return formas.Select(item =>
        {
            var codigo = Codigo(item.CodigoTpag);
            return new CardapioForma
            {
                Id = item.Id,
                Descricao = item.Descricao,
                Pix = codigo == "17",
                Cartao = codigo is "03" or "04"
            };
        }).ToList();
    }

    private async Task<Guid> EmpresaDaLojaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var loja = await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new DomainException("Loja não encontrada.");
        var empresaId = _db.Entry(loja).Property<Guid>("EmpresaId").CurrentValue;
        if (empresaId == Guid.Empty)
            throw new DomainException("Loja sem empresa.");
        return empresaId;
    }

    private async Task<Cliente?> AcharClienteAsync(Guid lojaId, string telefone, CancellationToken cancellationToken)
    {
        var empresaId = await EmpresaDaLojaAsync(lojaId, cancellationToken);
        var pessoas = await _db.Clientes
            .Where(item => EF.Property<Guid>(item, "EmpresaId") == empresaId && item.DeletedAt == null)
            .ToListAsync(cancellationToken);
        return pessoas.FirstOrDefault(item => Casa(item.Telefone, telefone) || Casa(item.TelefoneSecundario, telefone));
    }

    private async Task CobrarAsync(PedidoCanal pedido, CancellationToken cancellationToken)
    {
        var resultado = await _pix.CriarAsync(pedido.LojaId, pedido.Total, pedido.Numero, cancellationToken);
        pedido.ReferenciaPix = resultado.Txid;
        pedido.PayloadPix = resultado.CopiaECola;
        pedido.PixExpiraEm = resultado.ExpiraEm;
        pedido.CobrancaPix = (int)EstadoCobrancaPix.Aguardando;
        pedido.VersaoCobranca++;
        pedido.UpdatedAt = DateTime.UtcNow;
    }

    private async Task ExpirarAsync(PedidoCanal pedido, CancellationToken cancellationToken)
    {
        if (pedido.CobrancaPix != (int)EstadoCobrancaPix.Aguardando)
            return;
        if (pedido.PixExpiraEm is null || pedido.PixExpiraEm > DateTime.UtcNow)
            return;
        pedido.CobrancaPix = (int)EstadoCobrancaPix.Expirado;
        pedido.PayloadPix = null;
        pedido.VersaoCobranca++;
        pedido.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<PedidoCanal> ExigirTokenAsync(Guid id, string token, CancellationToken cancellationToken)
    {
        var pedido = await _db.PedidosCanal.Include(item => item.Itens).FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainException("Pedido não encontrado.");
        if (!string.Equals(pedido.TokenPagina, token, StringComparison.Ordinal))
            throw new DomainException("Pedido não encontrado.");
        return pedido;
    }

    private async Task AvisarPedidoAsync(PedidoCanal pedido, CancellationToken cancellationToken)
    {
        var texto = pedido.CobrancaPix == (int)EstadoCobrancaPix.Aguardando
            ? $"Pedido {pedido.Numero}. Pague o PIX de {pedido.Total:C}.\n{pedido.PayloadPix}"
            : $"Pedido {pedido.Numero} confirmado. Total {pedido.Total:C}.";
        byte[]? png = pedido.CobrancaPix == (int)EstadoCobrancaPix.Aguardando && !string.IsNullOrWhiteSpace(pedido.PayloadPix)
            ? QrImagem.Png(pedido.PayloadPix)
            : null;
        await EnviarAsync(pedido.LojaId, pedido.WaId!, texto, png, cancellationToken);
    }

    private async Task EnviarAsync(Guid lojaId, string waId, string texto, byte[]? png, CancellationToken cancellationToken)
    {
        var numero = await _db.NumerosWhatsApp.FirstOrDefaultAsync(item => item.LojaId == lojaId, cancellationToken);
        if (numero is null)
            return;
        if (png is null)
            await _envio.EnviarTextoAsync(numero.PhoneNumberId, waId, texto, cancellationToken);
        else
            await _envio.EnviarImagemAsync(numero.PhoneNumberId, waId, png, texto, cancellationToken);
    }

    private static PedidoRemoto ParaRemoto(PedidoCanal pedido)
        => new()
        {
            Id = pedido.Id,
            LojaId = pedido.LojaId,
            Canal = CanalPedido.WhatsApp,
            IdExterno = pedido.IdExterno,
            Numero = pedido.Numero,
            Status = StatusPedido.Recebido,
            TipoEntrega = (TipoEntregaPedido)pedido.TipoEntrega,
            ClienteId = pedido.ClienteId,
            ClienteNome = pedido.ClienteNome,
            Telefone = pedido.Telefone,
            Endereco = pedido.Endereco,
            Observacao = pedido.Observacao,
            Subtotal = pedido.Subtotal,
            Desconto = pedido.Desconto,
            Acrescimo = pedido.Acrescimo,
            Total = pedido.Total,
            FormaPagamentoId = pedido.FormaPagamentoId,
            FormaPagamentoDescricao = pedido.FormaPagamentoDescricao,
            Pagamento = SituacaoPagamentoPedido.Pendente,
            LevaMaquineta = pedido.LevaMaquineta,
            MomentoPix = (MomentoPix)pedido.MomentoPix,
            CobrancaPix = (EstadoCobrancaPix)pedido.CobrancaPix,
            ReferenciaPix = pedido.ReferenciaPix,
            CriadoEm = pedido.CriadoEm,
            UpdatedAt = pedido.UpdatedAt,
            Itens = pedido.Itens.Select(item => new PedidoItemRemoto
            {
                Id = item.Id,
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount,
                Observacao = item.Observacao
            }).ToList()
        };

    private static PedidoAberto Aberto(PedidoCanal pedido)
        => new()
        {
            Id = pedido.Id,
            Numero = pedido.Numero,
            Token = pedido.TokenPagina,
            Total = pedido.Total,
            CopiaECola = pedido.CobrancaPix == (int)EstadoCobrancaPix.Aguardando ? pedido.PayloadPix : null,
            Cobranca = (EstadoCobrancaPix)pedido.CobrancaPix,
            Momento = (MomentoPix)pedido.MomentoPix,
            Forma = pedido.FormaPagamentoDescricao
        };

    private static string TextoStatus(string numero, StatusPedido status) => status switch
    {
        StatusPedido.Aceito => $"Pedido {numero} aceito.",
        StatusPedido.EmPreparo => $"Pedido {numero} está em preparo.",
        StatusPedido.Pronto => $"Pedido {numero} está pronto.",
        StatusPedido.SaiuParaEntrega => $"Pedido {numero} saiu para entrega.",
        StatusPedido.Finalizado => $"Pedido {numero} finalizado. Obrigado.",
        StatusPedido.Cancelado => $"Pedido {numero} foi cancelado.",
        _ => $"Pedido {numero}: {PedidoTexto.Status(status)}."
    };

    internal static string Digitos(string? valor)
        => new(string.Concat((valor ?? string.Empty).Where(char.IsDigit)));

    private static bool Casa(string? cadastro, string informado)
    {
        var atual = Digitos(cadastro);
        if (atual.Length < 8 || informado.Length < 8)
            return false;
        return atual.EndsWith(informado, StringComparison.Ordinal) || informado.EndsWith(atual, StringComparison.Ordinal);
    }

    private static string Codigo(string? codigo)
    {
        var digitos = Digitos(codigo);
        return digitos.Length >= 2 ? digitos[^2..] : digitos.PadLeft(2, '0');
    }

    private static string? Cortar(string? texto, int maximo)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        var limpo = texto.Trim();
        return limpo.Length <= maximo ? limpo : limpo[..maximo];
    }

    internal static decimal LerQuantidade(string texto)
    {
        var limpo = texto.Trim().Replace(" ", string.Empty);
        if (decimal.TryParse(limpo, NumberStyles.Number, new CultureInfo("pt-BR"), out var br) && br > 0)
            return br;
        if (decimal.TryParse(limpo, NumberStyles.Number, CultureInfo.InvariantCulture, out var inv) && inv > 0)
            return inv;
        return 0;
    }
}

public sealed class CardapioDados
{
    public string Loja { get; set; } = string.Empty;
    public string? Telefone { get; set; }
    public List<CardapioCategoria> Categorias { get; set; } = [];
    public List<CardapioProduto> Produtos { get; set; } = [];
    public List<CardapioForma> Formas { get; set; } = [];
}

public sealed class CardapioCategoria
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
}

public sealed class CardapioProduto
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Preco { get; set; }
    public List<Guid> Categorias { get; set; } = [];
}

public sealed class CardapioForma
{
    public Guid Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Pix { get; set; }
    public bool Cartao { get; set; }
}

public sealed class PedidoCardapio
{
    public string? IdExterno { get; set; }
    public string? Nome { get; set; }
    public string? Telefone { get; set; }
    public string? Endereco { get; set; }
    public string? Observacao { get; set; }
    public TipoEntregaPedido TipoEntrega { get; set; }
    public Guid FormaPagamentoId { get; set; }
    public MomentoPix MomentoPix { get; set; }
    public string? WaToken { get; set; }
    public string? WaId { get; set; }
    public List<ItemCardapio> Itens { get; set; } = [];
}

public sealed class ItemCardapio
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string? Observacao { get; set; }
}

public sealed class PedidoAberto
{
    public Guid Id { get; set; }
    public string Numero { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string? CopiaECola { get; set; }
    public string? Forma { get; set; }
    public EstadoCobrancaPix Cobranca { get; set; }
    public MomentoPix Momento { get; set; }
}
