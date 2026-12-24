using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.API.BackgroundJobs;

public class SlaEscalationBackgroundService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<SlaEscalationBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = configuration.GetValue("SlaEscalation:Enabled", true);
        if (!enabled)
        {
            logger.LogInformation("SLA Escalation background worker is disabled via configuration.");
            return;
        }

        var intervalMinutes = Math.Max(1, configuration.GetValue("SlaEscalation:IntervalMinutes", 5));
        logger.LogInformation("SLA Escalation background worker started (interval: {IntervalMinutes} min).", intervalMinutes);

        // Initial small delay so startup completes cleanly before first sweep
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunSweepAsync(stoppingToken);

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task RunSweepAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var slaService = scope.ServiceProvider.GetRequiredService<ISlaEscalationService>();
            var sessionRepo = scope.ServiceProvider.GetRequiredService<ITokenSessionRepository>();

            var result = await slaService.ProcessOverdueTicketsAsync(cancellationToken);
            if (result.EscalatedCount > 0)
            {
                logger.LogInformation(
                    "SLA sweep escalated {EscalatedCount} overdue tickets and dispatched {NotificationsSent} reminder batches.",
                    result.EscalatedCount, result.NotificationsSent);
            }

            await sessionRepo.PurgeExpiredTokensAsync(DateTime.UtcNow, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during scheduled SLA escalation and token cleanup sweep.");
        }
    }
}
