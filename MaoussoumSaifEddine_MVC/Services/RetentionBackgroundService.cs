using MaoussoumSaifEddine_MVC.Models;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Services;

/// <summary>
/// Tâche de fond : exécute périodiquement la relance des clients inactifs (>= 14 jours, cooldown 14 jours).
/// Le déclenchement manuel côté Admin passe directement par <see cref="IRetentionService.RunAsync"/>.
/// </summary>
public class RetentionBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RetentionOptions _options;
    private readonly ILogger<RetentionBackgroundService> _logger;

    public RetentionBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<RetentionOptions> options,
        ILogger<RetentionBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("RetentionBackgroundService désactivé (Retention:Enabled = false).");
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, _options.InitialDelaySeconds)), stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.CheckIntervalMinutes)));
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Arrêt normal de l'application.
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var retention = scope.ServiceProvider.GetRequiredService<IRetentionService>();
            var result = await retention.RunAsync(manual: false, ct);

            if (result.NotificationsSent > 0)
            {
                _logger.LogInformation("Relance automatique : {Count} client(s) relancé(s) : {Names}",
                    result.NotificationsSent, string.Join(", ", result.Recipients));
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Une erreur ponctuelle (ex. SQL Server indisponible) ne doit pas arrêter le service.
            _logger.LogError(ex, "Erreur pendant la relance automatique des clients inactifs.");
        }
    }
}
