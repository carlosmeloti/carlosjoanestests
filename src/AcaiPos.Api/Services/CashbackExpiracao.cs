namespace AcaiPos.Api.Services;

public sealed class CashbackExpiracao : BackgroundService
{
    private readonly IServiceScopeFactory _escopos;
    private readonly ILogger<CashbackExpiracao> _logger;

    public CashbackExpiracao(IServiceScopeFactory escopos, ILogger<CashbackExpiracao> logger)
    {
        _escopos = escopos;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var escopo = _escopos.CreateScope();
                var servico = escopo.ServiceProvider.GetRequiredService<CashbackServico>();
                await servico.AplicarVencimentosAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falha ao vencer cashback.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
