using System.Collections.Concurrent;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Api;

internal sealed class InMemorySessionRuntime : ISessionRuntime
{
    public const string UnreachableRepository = "https://github.com/example/unreachable.git";

    private readonly ConcurrentDictionary<SessionId, Session> _sessions = new();

    public ConcurrentDictionary<SessionId, string> Images { get; } = new();

    public Func<IList<string>, string>? CommandOutput { get; set; }

    public void Add(Session session) => _sessions[session.Id] = session;

    public SessionLimits? LastLimits { get; private set; }

    public Task<Session> StartAsync(SessionId id, RepositoryUrl repository, string image, SessionLimits limits, CancellationToken cancellationToken)
    {
        Images[id] = image;
        LastLimits = limits;
        return repository.ToString() == UnreachableRepository
            ? Task.FromException<Session>(new CheckoutFailedException($"Could not fetch {repository}."))
            : Task.FromResult(_sessions.GetOrAdd(id, key => new Session(key, SessionState.Running, DateTimeOffset.UtcNow)));
    }

    public Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Session>>([.. _sessions.Values]);

    public Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.GetValueOrDefault(id));

    public Task<string?> ReadCommandOutputAsync(
        SessionId id,
        IList<string> command,
        int maximumBytes,
        TimeSpan timeout,
        CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.ContainsKey(id) ? CommandOutput?.Invoke(command) ?? (command.Count > 3 ? "ok\n" : "complete\na\0\n\nabc1234\tFix it\0\ndiff --git a/a b/a\n") : null);

    public Task<bool> StopAsync(SessionId id, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.TryRemove(id, out _));

    public Task<bool> DeleteAsync(SessionId id, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.TryRemove(id, out _));
}
