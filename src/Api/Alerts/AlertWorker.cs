using Data;
using Entities;

namespace Api.Alerts;

public class AlertWorker : BackgroundService
{
    private static readonly TimeSpan INTERVAL = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly EmailSender _email;
    private readonly ILogger<AlertWorker> _logger;
    private bool _warnedNotConfigured;

    public AlertWorker(IServiceScopeFactory scopes, EmailSender email, ILogger<AlertWorker> logger)
    {
        _scopes = scopes;
        _email = email;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

            using var timer = new PeriodicTimer(INTERVAL);
            do
            {
                await runOnce(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    private async Task runOnce(CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReadingRepository>();

        List<PendingAlert> pending;
        try
        {
            pending = await repository.evaluateAlertsAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Alert evaluation failed");
            return;
        }

        foreach (var alert in pending)
        {
            if (!_email.IsConfigured)
            {
                if (!_warnedNotConfigured)
                {
                    _logger.LogWarning(
                        "Alerts are open but the Smtp section is not configured, so no emails are sent."
                    );
                    _warnedNotConfigured = true;
                }
                break;
            }

            try
            {
                if (alert.Recipients.Count == 0)
                {
                    _logger.LogWarning(
                        "Alert {AlertId} has no recipients in organization {Organization}",
                        alert.AlertId,
                        alert.Organization
                    );
                }
                else
                {
                    string problem =
                        alert.Kind == "offline" ? "device offline" : $"{alert.Kind} out of range";

                    await _email.SendAsync(
                        alert.Recipients,
                        $"[Yukimushi] {alert.Logger}: {problem}",
                        $"Organization: {alert.Organization}\n"
                            + $"Device: {alert.Logger}\n"
                            + $"Problem: {alert.Message}\n"
                            + $"Started: {alert.StartedAt:yyyy-MM-dd HH:mm:ss} UTC\n",
                        cancellationToken
                    );
                }

                await repository.markAlertEmailedAsync(alert.AlertId, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Could not email alert {AlertId}", alert.AlertId);
            }
        }
    }
}
