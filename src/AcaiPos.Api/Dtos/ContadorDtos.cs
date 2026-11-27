namespace AcaiPos.Api.Dtos;

public sealed record CnpjLojaPedido(string Cnpj);

public sealed record DesafioContadorPedido(string Cnpj);

public sealed record DesafioContadorResposta(string Nonce, DateTime ExpiraEm);

public sealed record SessaoContadorPedido(string Cnpj, string Certificado, string Nonce, string Assinatura);

public sealed record SessaoContadorResposta(string AccessToken, int ExpiresIn, Guid LojaId, string Cnpj, string NomeLoja);

public sealed record VendaFiscalResumo(
    Guid Id,
    string Ticket,
    DateTime VendidaEm,
    decimal Total,
    string Status,
    string? Chave,
    int Serie,
    int Numero,
    string StatusFiscal,
    bool TemEvento);

public sealed record ItemFiscal(string Nome, string Sku, decimal Quantidade, decimal Preco, decimal Subtotal);

public sealed record PagamentoFiscal(string Descricao, decimal Valor);

public sealed record VendaFiscalDetalhe(
    Guid Id,
    string Ticket,
    DateTime VendidaEm,
    decimal Subtotal,
    decimal Desconto,
    decimal Acrescimo,
    decimal Total,
    string Status,
    string? Chave,
    int Serie,
    int Numero,
    string StatusFiscal,
    bool TemEvento,
    IReadOnlyList<ItemFiscal> Itens,
    IReadOnlyList<PagamentoFiscal> Pagamentos);
