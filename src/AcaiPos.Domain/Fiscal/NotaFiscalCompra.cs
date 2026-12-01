namespace AcaiPos.Domain.Fiscal;

public sealed record NotaFiscalCompra(
    string Chave,
    string Numero,
    string Serie,
    DateTime Emissao,
    decimal Total,
    ParticipanteNota Emitente,
    ParticipanteNota Destinatario,
    IReadOnlyList<ItemNotaFiscal> Itens);

public sealed record ParticipanteNota(
    string Documento,
    string Nome,
    string? Fantasia,
    string? InscricaoEstadual,
    string? Logradouro,
    string? Numero,
    string? Bairro,
    string? Municipio,
    string? Uf,
    string? Cep,
    string? Telefone,
    string? Complemento = null,
    string? CodigoMunicipio = null,
    string? CodigoPais = null,
    string? Pais = null,
    string? InscricaoEstadualSt = null,
    string? InscricaoMunicipal = null,
    string? Cnae = null,
    string? Crt = null);

public sealed record ItemNotaFiscal(
    int Numero,
    string Codigo,
    string Descricao,
    string? CodigoBarras,
    string Unidade,
    decimal Quantidade,
    decimal ValorUnitario,
    decimal ValorProduto,
    string Ncm,
    string? Cest,
    int Origem,
    ImpostoNota Icms,
    ImpostoNota Ipi,
    ImpostoNota Pis,
    ImpostoNota Cofins);

public sealed record ImpostoNota(string? Cst, decimal Base, decimal Aliquota, decimal Valor);
