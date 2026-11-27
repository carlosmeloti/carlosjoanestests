using System.Text.Json;
using System.Text.Json.Serialization;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Sync;

public static class JsonLote
{
    public static JsonSerializerOptions Opcoes { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

public sealed class CorpoLote
{
    public List<VendaLote> Vendas { get; set; } = [];
    public List<CaixaLote> Caixas { get; set; } = [];
    public List<MovimentoCaixaLote> MovimentacoesCaixa { get; set; } = [];
    public List<MovimentoEstoqueLote> MovimentacoesEstoque { get; set; } = [];
    public List<DocumentoFiscalLote> DocumentosFiscais { get; set; } = [];
}

public sealed class VendaLote
{
    public Guid Id { get; set; }
    public Guid CashRegisterId { get; set; }
    public Guid TerminalId { get; set; }
    public Guid StoreId { get; set; }
    public Guid OperatorId { get; set; }
    public DateTime? SoldAt { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal SurchargeAmount { get; set; }
    public decimal Total { get; set; }
    public SaleStatus Status { get; set; }
    public SaleOrigin Origin { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? CancelledByOperatorId { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string? CpfConsumidor { get; set; }
    public Guid? ClienteId { get; set; }
    public string? ClienteNome { get; set; }
    public Guid? VendedorId { get; set; }
    public string? VendedorNome { get; set; }
    public decimal Comissao { get; set; }
    public decimal CashbackValor { get; set; }
    public Guid? CashbackReservaId { get; set; }
    public TratamentoFiscalCashback? CashbackTratamento { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<ItemLote> Itens { get; set; } = [];
    public List<PagamentoLote> Pagamentos { get; set; } = [];
}

public sealed class ItemLote
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class PagamentoLote
{
    public Guid Id { get; set; }
    public Guid FormaPagamentoId { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? AmountReceived { get; set; }
    public decimal ChangeAmount { get; set; }
    public string? ExternalReference { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTime? PaidAt { get; set; }
}

public sealed class CaixaLote
{
    public Guid Id { get; set; }
    public Guid TerminalId { get; set; }
    public Guid StoreId { get; set; }
    public Guid OperatorId { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal OpeningAmount { get; set; }
    public decimal? CountedAmount { get; set; }
    public decimal? ExpectedAmount { get; set; }
    public decimal? DifferenceAmount { get; set; }
    public CashRegisterStatus Status { get; set; }
    public Guid? ClosedByOperatorId { get; set; }
    public string? ClosingNotes { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public sealed class MovimentoCaixaLote
{
    public Guid Id { get; set; }
    public Guid CashRegisterId { get; set; }
    public Guid TerminalId { get; set; }
    public Guid OperatorId { get; set; }
    public CashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime? OccurredAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class DocumentoFiscalLote
{
    public Guid Id { get; set; }
    public Guid? SaleId { get; set; }
    public Guid StoreId { get; set; }
    public Guid TerminalId { get; set; }
    public int Modelo { get; set; }
    public int Serie { get; set; }
    public int Numero { get; set; }
    public string? Chave { get; set; }
    public int TipoEmissao { get; set; }
    public StatusDocumentoFiscal Status { get; set; }
    public string? Protocolo { get; set; }
    public string? ProtocoloCancelamento { get; set; }
    public string? CStat { get; set; }
    public string? Motivo { get; set; }
    public string? QrCode { get; set; }
    public string? UrlChave { get; set; }
    public string? Xml { get; set; }
    public string? XmlEvento { get; set; }
    public DateTime? EmitidoEm { get; set; }
    public DateTime? AutorizadoEm { get; set; }
    public DateTime? CanceladoEm { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public sealed class MovimentoEstoqueLote
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid? SaleId { get; set; }
    public Guid? OperatorId { get; set; }
    public StockMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal PreviousQuantity { get; set; }
    public decimal ResultingQuantity { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Observacao { get; set; }
    public Guid? OperacaoId { get; set; }
    public Guid? MovimentoManualId { get; set; }
    public DateTime? OccurredAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public enum TipoResultadoEnvio
{
    Aceito,
    Recusado,
    Transitorio
}

public sealed record ResultadoEnvio(TipoResultadoEnvio Tipo, int? HttpStatus, string? Mensagem)
{
    public static ResultadoEnvio Aceito() => new(TipoResultadoEnvio.Aceito, 200, null);

    public static ResultadoEnvio Recusado(int status, string mensagem) => new(TipoResultadoEnvio.Recusado, status, mensagem);

    public static ResultadoEnvio Transitorio(int? status, string mensagem) => new(TipoResultadoEnvio.Transitorio, status, mensagem);
}

public interface ISyncTransporte
{
    Task<ResultadoEnvio> EnviarAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        CorpoLote corpo,
        CancellationToken cancellationToken = default);

    Task<ResultadoSemeadura> SemearCatalogoAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        SemeaduraRemota corpo,
        CancellationToken cancellationToken = default);

    Task<CatalogoRecebido?> ObterCatalogoAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        DateTime? desde,
        CancellationToken cancellationToken = default);

    Task<ResultadoPreco> EnviarPrecoAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        PrecoRemoto preco,
        CancellationToken cancellationToken = default);

    Task<ResultadoImagens> EnviarImagensAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        ImagensProdutoRemotas imagens,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new ResultadoImagens(false, null, null, "Transporte sem imagens."));

    Task<PessoaRemota?> EnviarPessoaAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        string caminho,
        PessoaRemota pessoa,
        CancellationToken cancellationToken = default);

    Task<PessoasRecebidas?> ObterPessoasAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        string caminho,
        DateTime? desde,
        CancellationToken cancellationToken = default);

    Task<UsuariosRecebidos?> ObterUsuariosAsync(
        string enderecoApi,
        Guid terminalId,
        string segredo,
        DateTime? desde,
        CancellationToken cancellationToken = default);
}

public sealed class EnderecoRemoto
{
    public Guid Id { get; set; }
    public string? Apelido { get; set; }
    public string Logradouro { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string? Complemento { get; set; }
    public string Bairro { get; set; } = string.Empty;
    public string Cidade { get; set; } = string.Empty;
    public string Uf { get; set; } = string.Empty;
    public string Cep { get; set; } = string.Empty;
    public string? Ibge { get; set; }
    public bool Entrega { get; set; }
}

public sealed class PessoaRemota
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefone { get; set; }
    public string? TelefoneSecundario { get; set; }
    public byte[]? Foto { get; set; }
    public decimal Comissao { get; set; }
    public List<EnderecoRemoto>? Enderecos { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class PessoasRecebidas
{
    public List<PessoaRemota> Pessoas { get; set; } = [];
}

public sealed class UsuarioRecebido
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PinHash { get; set; } = string.Empty;
    public UserRole Papel { get; set; }
    public List<string> Permissoes { get; set; } = [];
    public bool IsActive { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class UsuariosRecebidos
{
    public List<UsuarioRecebido> Usuarios { get; set; } = [];
}
