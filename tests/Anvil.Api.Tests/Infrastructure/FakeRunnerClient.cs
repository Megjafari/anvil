using System.Collections.Concurrent;
using System.Net.WebSockets;
using Anvil.Api.Runner;

namespace Anvil.Api.Tests.Infrastructure;

internal sealed class FakeRunnerClient : IRunnerClient
{
    public ConcurrentQueue<(string Operation, Guid SessionId)> Calls { get; } = new();

    public ConcurrentDictionary<Guid, string> CloneUrls { get; } = new();

    public ConcurrentDictionary<Guid, RunnerSession> Containers { get; } = new();

    public bool FailListing { get; set; }

    public bool FailStarts { get; set; }

    public string? CheckoutFailure { get; set; }

    public TaskCompletionSource? StartGate { get; set; }

    public Func<Guid, int, int, CancellationToken, Task<WebSocket>>? TerminalFactory { get; set; }

    public RunnerGitHubRepositoryList GitHubRepositories { get; set; } = new(false, []);

    public string? GitHubFailure { get; set; }

    public async Task StartSessionAsync(Guid sessionId, string cloneUrl, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("start", sessionId));
        CloneUrls[sessionId] = cloneUrl;

        if (StartGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        if (FailStarts)
        {
            throw new HttpRequestException("runner unavailable");
        }

        if (CheckoutFailure is { } reason)
        {
            throw new SessionStartFailedException(reason);
        }

        Containers[sessionId] = new RunnerSession(sessionId.ToString("N"), "Running", null);
    }

    public Task<IReadOnlyList<RunnerSession>> ListSessionsAsync(CancellationToken cancellationToken) =>
        FailListing
            ? Task.FromException<IReadOnlyList<RunnerSession>>(new HttpRequestException("runner unavailable"))
            : Task.FromResult<IReadOnlyList<RunnerSession>>([.. Containers.Values]);

    public void ReportActivity(Guid sessionId, string activity) =>
        Containers[sessionId] = Containers[sessionId] with { Activity = activity };

    public void ExitContainer(Guid sessionId) =>
        Containers[sessionId] = Containers[sessionId] with { State = "Exited", Activity = null };

    public Task StopSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("stop", sessionId));
        Containers.TryRemove(sessionId, out _);
        return Task.CompletedTask;
    }

    public Task DeleteSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("delete", sessionId));
        Containers.TryRemove(sessionId, out _);
        return Task.CompletedTask;
    }

    public Task<RunnerGitHubRepositoryList> ListGitHubRepositoriesAsync(CancellationToken cancellationToken) =>
        GitHubFailure is { } failure
            ? Task.FromException<RunnerGitHubRepositoryList>(new GitHubUnavailableException(failure))
            : Task.FromResult(GitHubRepositories);

    public Task<WebSocket> ConnectTerminalAsync(Guid sessionId, int columns, int rows, CancellationToken cancellationToken) =>
        TerminalFactory is { } factory
            ? factory(sessionId, columns, rows, cancellationToken)
            : Task.FromException<WebSocket>(new WebSocketException("No terminal configured."));
}
