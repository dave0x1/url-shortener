using System.Threading.Channels;

public sealed class ClickWorker(
    Channel<ClickEnqueued> channel,
    IServiceScopeFactory scopes,
    ILogger<ClickWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var click in channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<UrlDb>();

                db.ClickEvents.Add(new ClickEvent { UrlId = click.UrlId, ClickedAt = click.At });
                await db.SaveChangesAsync(cts.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to persist click for {UrlId}", click.UrlId);
            }
        }
    }

    public override async Task StopAsync(CancellationToken stoppingToken)
    {
        channel.Writer.TryComplete();
        await base.StopAsync(stoppingToken);
        if (channel.Reader.CanCount && channel.Reader.Count > 0)
            logger.LogWarning("Shutdown timed out with {Count} clicks unsaved", channel.Reader.Count);
    }
}

public sealed record ClickEnqueued(int UrlId, DateTimeOffset At);