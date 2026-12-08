namespace Anvil.Runner.Sessions;

public interface ISessionRuntime
{
    Task<Session> StartAsync(SessionId id, RepositoryUrl repository, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken);

    Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken);

    Task<SessionDiff?> DiffAsync(SessionId id, CancellationToken cancellationToken);

    Task<bool> StopAsync(SessionId id, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(SessionId id, CancellationToken cancellationToken);
}
