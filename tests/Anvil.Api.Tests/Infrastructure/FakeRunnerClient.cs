using System.Collections.Concurrent;
using System.Net.WebSockets;
using Anvil.Api.Credentials;
using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Anvil.Api.Settings;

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

    public Func<Task>? AfterListing { get; set; }

    public Func<Guid, int, int, CancellationToken, Task<WebSocket>>? TerminalFactory { get; set; }

    public RunnerGitHubRepositoryList GitHubRepositories { get; set; } = new(false, []);

    public bool FailDiffs { get; set; }

    public string? GitFailure { get; set; }

    public ConcurrentQueue<string> CommitMessages { get; } = new();

    public ConcurrentQueue<(FileAction Action, IReadOnlyList<string> Paths)> FileChanges { get; } = new();

    public string? GitHubFailure { get; set; }

    public ConcurrentDictionary<Guid, Toolchain> Toolchains { get; } = new();

    public async Task StartSessionAsync(
        Guid sessionId,
        string cloneUrl,
        Toolchain toolchain,
        string? buildCommand,
        string? testCommand,
        SessionLimitSettings limits,
        CancellationToken cancellationToken)
    {
        Calls.Enqueue(("start", sessionId));
        Limits[sessionId] = limits;
        CloneUrls[sessionId] = cloneUrl;
        Toolchains[sessionId] = toolchain;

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

    public async Task<IReadOnlyList<RunnerSession>> ListSessionsAsync(CancellationToken cancellationToken)
    {
        if (FailListing)
        {
            throw new HttpRequestException("runner unavailable");
        }

        IReadOnlyList<RunnerSession> listed = [.. Containers.Values];
        if (AfterListing is { } afterListing)
        {
            await afterListing();
        }

        return listed;
    }

    public void ReportActivity(Guid sessionId, string activity) =>
        Containers[sessionId] = Containers[sessionId] with { Activity = activity };

    public void ReportTitle(Guid sessionId, string title) =>
        Containers[sessionId] = Containers[sessionId] with { Title = title };

    public void RunContainer(Guid sessionId, string? activity = null) =>
        Containers[sessionId] = new RunnerSession(sessionId.ToString("N"), "Running", activity);

    public void ExitContainer(Guid sessionId) =>
        Containers[sessionId] = Containers[sessionId] with { State = "Exited", Activity = null };

    public RunnerServer? Server { get; set; }

    public IReadOnlyList<RunnerAgentImage> AgentImages { get; set; } = [];

    public Task<IReadOnlyList<RunnerAgentImage>> GetAgentImagesAsync(CancellationToken cancellationToken) => Task.FromResult(AgentImages);

    public bool CredentialsEditable { get; set; } = true;

    public ConcurrentDictionary<CredentialKind, string> Credentials { get; } = new();

    public Task<RunnerCredentials> GetCredentialsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new RunnerCredentials(
            CredentialsEditable,
            Credentials.ContainsKey(CredentialKind.ClaudeCode),
            Credentials.ContainsKey(CredentialKind.GitHub)));

    public Task SetCredentialAsync(CredentialKind kind, string value, CancellationToken cancellationToken)
    {
        if (!CredentialsEditable)
        {
            throw new InvalidOperationException("This runner reads its tokens from its environment.");
        }

        Credentials[kind] = value;
        return Task.CompletedTask;
    }

    public ConcurrentDictionary<Guid, RunnerPullRequest> PullRequests { get; } = new();

    public bool FailPullRequests { get; set; }

    public Task<RunnerPullRequest?> FindPullRequestAsync(Guid sessionId, string cloneUrl, CancellationToken cancellationToken) =>
        FailPullRequests
            ? Task.FromException<RunnerPullRequest?>(new HttpRequestException("GitHub unavailable"))
            : Task.FromResult(PullRequests.GetValueOrDefault(sessionId));

    public Task<RunnerServer> GetServerAsync(CancellationToken cancellationToken) =>
        Server is { } server
            ? Task.FromResult(server)
            : Task.FromException<RunnerServer>(new HttpRequestException("runner unavailable"));

    public Task<RunnerDiff?> FindDiffAsync(Guid sessionId, CancellationToken cancellationToken) =>
        FailDiffs
            ? Task.FromException<RunnerDiff?>(new HttpRequestException("runner unavailable"))
            : Task.FromResult(Containers.ContainsKey(sessionId) ? new RunnerDiff("diff --git a/a b/a\n", true, ["a"], [], [new RunnerCommit("abc1234", "Fix it")]) : null);

    public Task<RunnerGitResult?> ChangeFilesAsync(
        Guid sessionId,
        FileAction action,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        FileChanges.Enqueue((action, paths));
        return Task.FromResult(Containers.ContainsKey(sessionId) ? new RunnerGitResult(GitFailure is null, GitFailure ?? "") : null);
    }

    public Task<RunnerGitResult?> CommitAsync(Guid sessionId, string message, CancellationToken cancellationToken)
    {
        CommitMessages.Enqueue(message);
        return Task.FromResult(Containers.ContainsKey(sessionId) ? new RunnerGitResult(GitFailure is null, GitFailure ?? "") : null);
    }

    public Task<RunnerPushResult?> PushAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(Containers.ContainsKey(sessionId)
            ? new RunnerPushResult(GitFailure is null, $"anvil/{sessionId:N}", GitFailure ?? "")
            : null);

    public ConcurrentQueue<(Guid SessionId, Guid RunId, RunnerRun Run)> Runs { get; } = new();

    public bool RunIsGoing { get; set; }

    public ConcurrentQueue<Guid> StoppedRuns { get; } = new();

    public Task<RunnerStartedRun?> StartRunAsync(Guid sessionId, string name, string command, CancellationToken cancellationToken)
    {
        if (!Containers.ContainsKey(sessionId))
        {
            return Task.FromResult<RunnerStartedRun?>(null);
        }

        if (RunIsGoing)
        {
            return Task.FromResult<RunnerStartedRun?>(new RunnerStartedRun(null));
        }

        var id = Guid.CreateVersion7();
        Runs.Enqueue((sessionId, id, new RunnerRun(id.ToString("N"), name, command, "Running", null, DateTimeOffset.UtcNow, null)));
        return Task.FromResult<RunnerStartedRun?>(new RunnerStartedRun(id.ToString("N")));
    }

    public Task<IReadOnlyList<RunnerRun>?> ListRunsAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RunnerRun>?>(
            Containers.ContainsKey(sessionId) ? [.. Runs.Where(run => run.SessionId == sessionId).Select(run => run.Run)] : null);

    public Task<RunnerRunOutput?> FindRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken) =>
        Task.FromResult(Runs.Where(run => run.SessionId == sessionId && run.RunId == runId)
            .Select(run => new RunnerRunOutput(run.Run, "output", false))
            .SingleOrDefault());

    public Task<bool> StopRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken)
    {
        StoppedRuns.Enqueue(runId);
        return Task.FromResult(Runs.Any(run => run.SessionId == sessionId && run.RunId == runId));
    }

    public ConcurrentQueue<(Guid SessionId, string CheckpointId)> Restores { get; } = new();

    public bool CheckpointsOutdated { get; set; }

    public Task<IReadOnlyList<RunnerCheckpoint>?> ListCheckpointsAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Checkpoint<IReadOnlyList<RunnerCheckpoint>>(
            sessionId,
            [new RunnerCheckpoint("1765400000000", "Before: add dark mode", DateTimeOffset.FromUnixTimeMilliseconds(1765400000000))]);

    public Task<RunnerCreatedCheckpoint?> CreateCheckpointAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Checkpoint(sessionId, new RunnerCreatedCheckpoint("1765400001000"));

    public Task<RunnerCheckpointChanges?> FindCheckpointChangesAsync(Guid sessionId, string checkpointId, CancellationToken cancellationToken) =>
        Checkpoint(sessionId, checkpointId == "1765400000000" ? new RunnerCheckpointChanges(1, [new RunnerCheckpointFile("M", "a.txt")]) : null);

    public async Task<bool> RestoreCheckpointAsync(Guid sessionId, string checkpointId, CancellationToken cancellationToken)
    {
        var found = await FindCheckpointChangesAsync(sessionId, checkpointId, cancellationToken) is not null;
        if (found)
        {
            Restores.Enqueue((sessionId, checkpointId));
        }

        return found;
    }

    private Task<T?> Checkpoint<T>(Guid sessionId, T? value)
        where T : class =>
        CheckpointsOutdated
            ? Task.FromException<T?>(new CheckpointsUnavailableException("Stop and start the session to use checkpoints."))
            : Task.FromResult(Containers.TryGetValue(sessionId, out var container) && container.State == "Running" ? value : null);

    public ConcurrentQueue<(Guid SessionId, string Text)> Inputs { get; } = new();

    public Task<bool> SendInputAsync(Guid sessionId, string text, CancellationToken cancellationToken)
    {
        Inputs.Enqueue((sessionId, text));
        return Task.FromResult(Containers.ContainsKey(sessionId));
    }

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

    public ConcurrentDictionary<Guid, SessionLimitSettings> Limits { get; } = new();

    public RunnerTelegram Telegram { get; set; } = new(true, null, null);

    public Task<RunnerTelegram> GetTelegramAsync(CancellationToken cancellationToken) => Task.FromResult(Telegram);

    public Task SetTelegramAsync(string botToken, long userId, CancellationToken cancellationToken)
    {
        if (!Telegram.IsEditable)
        {
            throw new InvalidOperationException("This runner cannot keep Telegram settings.");
        }

        Telegram = new RunnerTelegram(true, botToken, userId);
        return Task.CompletedTask;
    }

    public RunnerGitHubContributions GitHubContributions { get; set; } = new(false, 0, []);

    public Task<RunnerGitHubContributions> GetGitHubContributionsAsync(CancellationToken cancellationToken) =>
        GitHubFailure is { } failure
            ? Task.FromException<RunnerGitHubContributions>(new GitHubUnavailableException(failure))
            : Task.FromResult(GitHubContributions);

    public Task<WebSocket> ConnectTerminalAsync(Guid sessionId, int columns, int rows, CancellationToken cancellationToken) =>
        TerminalFactory is { } factory
            ? factory(sessionId, columns, rows, cancellationToken)
            : Task.FromException<WebSocket>(new WebSocketException("No terminal configured."));

    public Func<Guid, int, CancellationToken, Task<WebSocket>>? PortFactory { get; set; }

    public Task<WebSocket> ConnectPortAsync(Guid sessionId, int port, CancellationToken cancellationToken) =>
        PortFactory is { } factory
            ? factory(sessionId, port, cancellationToken)
            : Task.FromException<WebSocket>(new WebSocketException("Nothing listens on the port."));
}
