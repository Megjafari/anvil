using Anvil.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Sessions;

public sealed class SessionLauncher(
    SessionLaunchQueue queue,
    IServiceScopeFactory scopes,
    ILogger<SessionLauncher> logger) : BackgroundService
{
    private const int ParallelLaunches = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueInterruptedLaunchesAsync(stoppingToken);
        await Parallel.ForEachAsync(
            queue.ReadAllAsync(stoppingToken),
            new ParallelOptions { MaxDegreeOfParallelism = ParallelLaunches, CancellationToken = stoppingToken },
            LaunchAsync);
    }

    private async Task RequeueInterruptedLaunchesAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var starting = await scope.ServiceProvider.GetRequiredService<AnvilDbContext>().Sessions
            .Where(session => session.State == SessionState.Starting)
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);

        foreach (var sessionId in starting)
        {
            queue.Enqueue(sessionId);
        }
    }

    private async ValueTask LaunchAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SessionService>().LaunchAsync(sessionId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Launching session {SessionId} failed", sessionId);
        }
    }
}
