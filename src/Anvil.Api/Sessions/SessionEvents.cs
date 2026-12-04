namespace Anvil.Api.Sessions;

public sealed class SessionEvents(IEnumerable<ISessionObserver> observers, ILogger<SessionEvents> logger)
{
    public Task ChangedAsync(Session session, CancellationToken cancellationToken)
    {
        var snapshot = SessionResponse.From(session);
        return NotifyAsync(observer => observer.SessionChangedAsync(snapshot, cancellationToken));
    }

    public Task DeletedAsync(Guid sessionId, CancellationToken cancellationToken) =>
        NotifyAsync(observer => observer.SessionDeletedAsync(sessionId, cancellationToken));

    private async Task NotifyAsync(Func<ISessionObserver, Task> notify)
    {
        foreach (var observer in observers)
        {
            try
            {
                await notify(observer);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "{Observer} could not handle a session event", observer.GetType().Name);
            }
        }
    }
}
