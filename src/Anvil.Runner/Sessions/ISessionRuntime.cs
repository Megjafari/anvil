namespace Anvil.Runner.Sessions;

public interface ISessionRuntime
{
    Task<Session> StartAsync(SessionId id, RepositoryUrl repository, CancellationToken cancellationToken);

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
