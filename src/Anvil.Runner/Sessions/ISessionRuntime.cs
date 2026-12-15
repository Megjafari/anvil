namespace Anvil.Runner.Sessions;

public interface ISessionRuntime
{
    // The image only applies when the session's container or pod is created, not to one that is already running.
    Task<Session> StartAsync(SessionId id, RepositoryUrl repository, string image, SessionLimits limits, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken);

    Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken);

    // Null when the session is not running.
    Task<string?> ReadCommandOutputAsync(
        SessionId id,
        IList<string> command,
        int maximumBytes,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<bool> StopAsync(SessionId id, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(SessionId id, CancellationToken cancellationToken);
}
