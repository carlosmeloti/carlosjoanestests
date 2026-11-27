using System.Text.Json;
using AcaiPos.Application.Sync;

namespace AcaiPos.Api.WhatsApp;

public sealed class CobrancaPixLocal : ICobrancaPix
{
    private readonly string _segredo;

    public CobrancaPixLocal(IConfiguration configuration)
    {
        _segredo = configuration["WhatsApp:PixSegredo"] ?? string.Empty;
    }

    public Task<ResultadoCobranca> CriarAsync(Guid lojaId, decimal valor, string numeroPedido, CancellationToken cancellationToken)
    {
        var txid = Guid.NewGuid().ToString("N")[..26];
        var payload = $"PIX|{numeroPedido}|{valor:0.00}|{txid}";
        return Task.FromResult(new ResultadoCobranca(txid, payload, DateTime.UtcNow.AddMinutes(30)));
    }

    public bool AssinaturaConfere(string? segredoRecebido)
        => _segredo.Length > 0 && string.Equals(_segredo, segredoRecebido, StringComparison.Ordinal);

    public AvisoPix? LerAviso(string corpo)
    {
        try
        {
            var aviso = JsonSerializer.Deserialize<Aviso>(corpo, JsonLote.Opcoes);
            if (aviso is null || string.IsNullOrWhiteSpace(aviso.Txid))
                return null;
            return new AvisoPix(
                aviso.Txid.Trim(),
                aviso.Valor,
                string.Equals(aviso.Status, "CONCLUIDA", StringComparison.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class Aviso
    {
        public string Txid { get; set; } = string.Empty;
        public decimal Valor { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
