namespace AcaiPos.Api.WhatsApp;

public interface ICobrancaPix
{
    Task<ResultadoCobranca> CriarAsync(Guid lojaId, decimal valor, string numeroPedido, CancellationToken cancellationToken);
    bool AssinaturaConfere(string? segredoRecebido);
    AvisoPix? LerAviso(string corpo);
}

public sealed record ResultadoCobranca(string Txid, string CopiaECola, DateTime ExpiraEm);

public sealed record AvisoPix(string Txid, decimal Valor, bool Concluida);
