using System.Net.WebSockets;

namespace Anvil.Api.Runner;

public interface IRunnerClient
{
    Task StartSessionAsync(Guid sessionId, string cloneUrl, CancellationToken cancellationToken);

    Task<IReadOnlyList<RunnerSession>> ListSessionsAsync(CancellationToken cancellationToken);

    Task<RunnerDiff?> FindDiffAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<RunnerPushResult?> PushAsync(Guid sessionId, string message, CancellationToken cancellationToken);

    // False when the session is not running.
    Task<bool> SendInputAsync(Guid sessionId, string text, CancellationToken cancellationToken);

    Task StopSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    Task DeleteSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<RunnerGitHubRepositoryList> ListGitHubRepositoriesAsync(CancellationToken cancellationToken);

    Task<WebSocket> ConnectTerminalAsync(Guid sessionId, int columns, int rows, CancellationToken cancellationToken);
}
