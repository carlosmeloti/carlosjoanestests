using System.Text.Json;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Api.WhatsApp;

public sealed class WhatsAppRobo
{
    private static readonly JsonSerializerOptions Json = JsonLote.Opcoes;
    private readonly WhatsAppServico _servico;

    public WhatsAppRobo(WhatsAppServico servico)
    {
        _servico = servico;
    }

    public async Task<IReadOnlyList<string>> TratarAsync(
        Guid lojaId,
        string waId,
        string texto,
        string baseUrl,
        CancellationToken cancellationToken)
    {
        var sessao = await _servico.SessaoAsync(lojaId, waId, cancellationToken);
        var rascunho = JsonSerializer.Deserialize<Rascunho>(sessao.Rascunho, Json) ?? new Rascunho();
        if (texto.Equals("menu", StringComparison.OrdinalIgnoreCase) || texto == "0")
        {
            sessao.Estado = "inicio";
            sessao.Rascunho = "{}";
            await _servico.SalvarSessaoAsync(sessao, cancellationToken);
            return [Menu(baseUrl, lojaId, sessao.TokenLink)];
        }

        try
        {
            var respostas = await PassoAsync(sessao, rascunho, lojaId, waId, texto, baseUrl, cancellationToken);
            if (sessao.Estado != "inicio")
                sessao.Rascunho = JsonSerializer.Serialize(rascunho, Json);
            await _servico.SalvarSessaoAsync(sessao, cancellationToken);
            return respostas;
        }
        catch (Exception ex) when (ex is AcaiPos.Domain.Common.DomainException or ArgumentException)
        {
            return [ex.Message];
        }
    }

    private async Task<IReadOnlyList<string>> PassoAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string waId,
        string texto,
        string baseUrl,
        CancellationToken cancellationToken)
    {
        switch (sessao.Estado)
        {
            case "categoria":
                return await EscolherCategoriaAsync(sessao, rascunho, lojaId, texto, cancellationToken);
            case "produto":
                return await EscolherProdutoAsync(sessao, rascunho, lojaId, texto, cancellationToken);
            case "quantidade":
                return Quantidade(sessao, rascunho, texto);
            case "adicional":
                return Adicional(sessao, rascunho, texto);
            case "mais":
                return await MaisAsync(sessao, texto, cancellationToken);
            case "tipo":
                return await TipoAsync(sessao, rascunho, lojaId, texto, cancellationToken);
            case "endereco":
                return await EnderecoAsync(sessao, rascunho, lojaId, texto, cancellationToken);
            case "forma":
                return await FormaAsync(sessao, rascunho, lojaId, texto, cancellationToken);
            case "momento":
                return Momento(sessao, rascunho, texto);
            case "nome":
                return Nome(sessao, rascunho, texto);
            case "confirma":
                return await ConfirmarAsync(sessao, rascunho, lojaId, waId, texto, cancellationToken);
            default:
                return await InicioAsync(sessao, lojaId, texto, baseUrl, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<string>> InicioAsync(
        SessaoWhatsApp sessao,
        Guid lojaId,
        string texto,
        string baseUrl,
        CancellationToken cancellationToken)
    {
        if (texto is "1" or "cardapio" or "cardápio")
            return [Link(baseUrl, lojaId, sessao.TokenLink)];
        if (texto is "2" or "pedido")
        {
            sessao.Estado = "categoria";
            return [await TextoCategoriasAsync(lojaId, cancellationToken)];
        }

        return [Menu(baseUrl, lojaId, sessao.TokenLink)];
    }

    private async Task<IReadOnlyList<string>> EscolherCategoriaAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string texto,
        CancellationToken cancellationToken)
    {
        var categorias = await _servico.CategoriasDaLojaAsync(lojaId, cancellationToken);
        if (!int.TryParse(texto, out var indice) || indice < 1 || indice > categorias.Count)
            return ["Escolha o número da categoria.", await TextoCategoriasAsync(lojaId, cancellationToken)];
        rascunho.CategoriaId = categorias[indice - 1].Id;
        sessao.Estado = "produto";
        return [await TextoProdutosAsync(lojaId, rascunho.CategoriaId.Value, cancellationToken)];
    }

    private async Task<IReadOnlyList<string>> EscolherProdutoAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string texto,
        CancellationToken cancellationToken)
    {
        var produtos = await _servico.ProdutosDaCategoriaAsync(lojaId, rascunho.CategoriaId ?? Guid.Empty, cancellationToken);
        if (!int.TryParse(texto, out var indice) || indice < 1 || indice > produtos.Count)
            return ["Escolha o número do produto."];
        var produto = produtos[indice - 1];
        rascunho.ProdutoId = produto.Id;
        rascunho.ProdutoNome = produto.Nome;
        rascunho.Sku = produto.Sku;
        rascunho.Preco = produto.Preco;
        sessao.Estado = "quantidade";
        return [$"Quantos {produto.Nome}?"];
    }

    private static IReadOnlyList<string> Quantidade(SessaoWhatsApp sessao, Rascunho rascunho, string texto)
    {
        var quantidade = WhatsAppServico.LerQuantidade(texto);
        if (quantidade <= 0)
            return ["Informe a quantidade."];
        rascunho.Quantidade = quantidade;
        sessao.Estado = "adicional";
        return ["Algum adicional? Escreva o texto ou envie - se não tiver."];
    }

    private static IReadOnlyList<string> Adicional(SessaoWhatsApp sessao, Rascunho rascunho, string texto)
    {
        var observacao = texto is "-" or "nao" or "não" ? null : texto;
        rascunho.Itens.Add(new ItemRascunho
        {
            ProductId = rascunho.ProdutoId ?? Guid.Empty,
            Nome = rascunho.ProdutoNome ?? "Item",
            Quantidade = rascunho.Quantidade,
            Preco = rascunho.Preco,
            Observacao = observacao
        });
        sessao.Estado = "mais";
        return ["Mais algum item? 1 sim, 2 não."];
    }

    private async Task<IReadOnlyList<string>> MaisAsync(SessaoWhatsApp sessao, string texto, CancellationToken cancellationToken)
    {
        if (texto == "1")
        {
            sessao.Estado = "categoria";
            return [await TextoCategoriasAsync(sessao.LojaId, cancellationToken)];
        }

        if (texto == "2")
        {
            sessao.Estado = "tipo";
            return ["1 retirada ou 2 entrega?"];
        }

        return ["Responda 1 para mais itens ou 2 para fechar."];
    }

    private async Task<IReadOnlyList<string>> TipoAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string texto,
        CancellationToken cancellationToken)
    {
        if (texto == "1")
        {
            rascunho.Tipo = (int)TipoEntregaPedido.Retirada;
            sessao.Estado = "forma";
            return [await TextoFormasAsync(lojaId, cancellationToken)];
        }

        if (texto == "2")
        {
            rascunho.Tipo = (int)TipoEntregaPedido.Entrega;
            sessao.Estado = "endereco";
            return ["Qual o endereço da entrega?"];
        }

        return ["Responda 1 para retirada ou 2 para entrega."];
    }

    private async Task<IReadOnlyList<string>> EnderecoAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string texto,
        CancellationToken cancellationToken)
    {
        if (texto.Length < 5)
            return ["Informe o endereço."];
        rascunho.Endereco = texto;
        sessao.Estado = "forma";
        return [await TextoFormasAsync(lojaId, cancellationToken)];
    }

    private async Task<IReadOnlyList<string>> FormaAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string texto,
        CancellationToken cancellationToken)
    {
        var formas = await _servico.FormasDaLojaAsync(lojaId, cancellationToken);
        if (!int.TryParse(texto, out var indice) || indice < 1 || indice > formas.Count)
            return [await TextoFormasAsync(lojaId, cancellationToken)];
        var forma = formas[indice - 1];
        rascunho.FormaId = forma.Id;
        rascunho.FormaPix = forma.Pix;
        if (forma.Pix)
        {
            sessao.Estado = "momento";
            return ["PIX agora (1) ou PIX no ato (2)?"];
        }

        sessao.Estado = "nome";
        return ["Qual o seu nome?"];
    }

    private static IReadOnlyList<string> Momento(SessaoWhatsApp sessao, Rascunho rascunho, string texto)
    {
        if (texto == "1")
            rascunho.Momento = (int)MomentoPix.Agora;
        else if (texto == "2")
            rascunho.Momento = (int)MomentoPix.NoAto;
        else
            return ["Responda 1 para PIX agora ou 2 para PIX no ato."];
        sessao.Estado = "nome";
        return ["Qual o seu nome?"];
    }

    private static IReadOnlyList<string> Nome(SessaoWhatsApp sessao, Rascunho rascunho, string texto)
    {
        if (texto.Length < 2)
            return ["Informe o nome."];
        rascunho.Nome = texto;
        if (string.IsNullOrWhiteSpace(rascunho.Nonce))
            rascunho.Nonce = Guid.NewGuid().ToString("N");
        sessao.Estado = "confirma";
        var total = rascunho.Itens.Sum(item => item.Quantidade * item.Preco);
        var linhas = string.Join("\n", rascunho.Itens.Select(item => $"{item.Quantidade:0.###} × {item.Nome}"));
        return [$"{linhas}\nTotal {total:C}\n1 confirma, 2 cancela."];
    }

    private async Task<IReadOnlyList<string>> ConfirmarAsync(
        SessaoWhatsApp sessao,
        Rascunho rascunho,
        Guid lojaId,
        string waId,
        string texto,
        CancellationToken cancellationToken)
    {
        if (texto == "2")
        {
            sessao.Estado = "inicio";
            sessao.Rascunho = "{}";
            return ["Pedido cancelado. Envie menu para começar de novo."];
        }

        if (texto != "1")
            return ["Responda 1 para confirmar ou 2 para cancelar."];

        await _servico.RegistrarAsync(lojaId, new PedidoCardapio
        {
            IdExterno = "bot-" + rascunho.Nonce,
            Nome = rascunho.Nome,
            Telefone = waId,
            WaId = waId,
            Endereco = rascunho.Endereco,
            TipoEntrega = (TipoEntregaPedido)rascunho.Tipo,
            FormaPagamentoId = rascunho.FormaId ?? Guid.Empty,
            MomentoPix = (MomentoPix)rascunho.Momento,
            Itens = rascunho.Itens.Select(item => new ItemCardapio
            {
                ProductId = item.ProductId,
                Quantity = item.Quantidade,
                Observacao = item.Observacao
            }).ToList()
        }, cancellationToken);
        sessao.Estado = "inicio";
        sessao.Rascunho = "{}";
        return [];
    }

    private async Task<string> TextoCategoriasAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var categorias = await _servico.CategoriasDaLojaAsync(lojaId, cancellationToken);
        if (categorias.Count == 0)
            return "A loja ainda não tem categoria ativa.";
        return "Categoria:\n" + string.Join("\n", categorias.Select((item, i) => $"{i + 1} {item.Nome}"));
    }

    private async Task<string> TextoProdutosAsync(Guid lojaId, Guid categoriaId, CancellationToken cancellationToken)
    {
        var produtos = await _servico.ProdutosDaCategoriaAsync(lojaId, categoriaId, cancellationToken);
        if (produtos.Count == 0)
            return "Essa categoria não tem produto ativo. Envie 0 para voltar.";
        return "Produto:\n" + string.Join("\n", produtos.Select((item, i) => $"{i + 1} {item.Nome} {item.Preco:C}"));
    }

    private async Task<string> TextoFormasAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var formas = await _servico.FormasDaLojaAsync(lojaId, cancellationToken);
        if (formas.Count == 0)
            return "A loja não tem forma de pagamento habilitada.";
        return "Forma pretendida:\n" + string.Join("\n", formas.Select((item, i) => $"{i + 1} {item.Descricao}"));
    }

    private static string Menu(string baseUrl, Guid lojaId, string token)
        => "1 Ver cardápio\n2 Fazer pedido aqui\n" + Link(baseUrl, lojaId, token);

    private static string Link(string baseUrl, Guid lojaId, string token)
        => $"{baseUrl.TrimEnd('/')}/cardapio/{lojaId}?wa={token}";

    private sealed class Rascunho
    {
        public List<ItemRascunho> Itens { get; set; } = [];
        public Guid? CategoriaId { get; set; }
        public Guid? ProdutoId { get; set; }
        public string? ProdutoNome { get; set; }
        public string? Sku { get; set; }
        public decimal Preco { get; set; }
        public decimal Quantidade { get; set; }
        public int Tipo { get; set; }
        public string? Endereco { get; set; }
        public Guid? FormaId { get; set; }
        public bool FormaPix { get; set; }
        public int Momento { get; set; }
        public string? Nome { get; set; }
        public string Nonce { get; set; } = string.Empty;
    }

    private sealed class ItemRascunho
    {
        public Guid ProductId { get; set; }
        public string Nome { get; set; } = string.Empty;
        public decimal Quantidade { get; set; }
        public decimal Preco { get; set; }
        public string? Observacao { get; set; }
    }
}
