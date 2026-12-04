namespace Anvil.Api.Sessions;

public interface ISessionObserver
{
    Task SessionChangedAsync(SessionResponse session, CancellationToken cancellationToken);

    Task SessionDeletedAsync(Guid sessionId, CancellationToken cancellationToken);
}
