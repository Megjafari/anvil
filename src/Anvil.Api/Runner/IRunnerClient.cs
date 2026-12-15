using System.Net.WebSockets;
using Anvil.Api.Credentials;
using Anvil.Api.Repositories;
using Anvil.Api.Sessions;
using Anvil.Api.Settings;

namespace Anvil.Api.Runner;

public interface IRunnerClient
{
    Task StartSessionAsync(
        Guid sessionId,
        string cloneUrl,
        Toolchain toolchain,
        string? buildCommand,
        string? testCommand,
        SessionLimitSettings limits,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RunnerSession>> ListSessionsAsync(CancellationToken cancellationToken);

    // Null when the session's branch has no pull request. Throws HttpRequestException when GitHub cannot answer.
    Task<RunnerPullRequest?> FindPullRequestAsync(Guid sessionId, string cloneUrl, CancellationToken cancellationToken);

    Task<RunnerServer> GetServerAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<RunnerAgentImage>> GetAgentImagesAsync(CancellationToken cancellationToken);

    Task<RunnerCredentials> GetCredentialsAsync(CancellationToken cancellationToken);

    // Throws InvalidOperationException when the runner's tokens cannot be changed from the app.
    Task SetCredentialAsync(CredentialKind kind, string value, CancellationToken cancellationToken);

    Task<RunnerTelegram> GetTelegramAsync(CancellationToken cancellationToken);

    // Throws InvalidOperationException when the runner cannot keep Telegram settings.
    Task SetTelegramAsync(string botToken, long userId, CancellationToken cancellationToken);

    Task<RunnerDiff?> FindDiffAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<RunnerGitResult?> ChangeFilesAsync(Guid sessionId, FileAction action, IReadOnlyList<string> paths, CancellationToken cancellationToken);

    Task<RunnerGitResult?> CommitAsync(Guid sessionId, string message, CancellationToken cancellationToken);

    Task<RunnerPushResult?> PushAsync(Guid sessionId, CancellationToken cancellationToken);

    // Null when the session is not running.
    Task<RunnerStartedRun?> StartRunAsync(Guid sessionId, string name, string command, CancellationToken cancellationToken);

    Task<IReadOnlyList<RunnerRun>?> ListRunsAsync(Guid sessionId, CancellationToken cancellationToken);

    // Null when the session is not running or has no such run.
    Task<RunnerRunOutput?> FindRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken);

    // False when the session is not running or has no such run.
    Task<bool> StopRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken);

    // Null when the session is not running. The checkpoint methods throw CheckpointsUnavailableException for a session
    // whose image has none.
    Task<IReadOnlyList<RunnerCheckpoint>?> ListCheckpointsAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<RunnerCreatedCheckpoint?> CreateCheckpointAsync(Guid sessionId, CancellationToken cancellationToken);

    // Null when the session is not running or has no such checkpoint.
    Task<RunnerCheckpointChanges?> FindCheckpointChangesAsync(Guid sessionId, string checkpointId, CancellationToken cancellationToken);

    // False when the session is not running or has no such checkpoint.
    Task<bool> RestoreCheckpointAsync(Guid sessionId, string checkpointId, CancellationToken cancellationToken);

    // False when the session is not running.
    Task<bool> SendInputAsync(Guid sessionId, string text, CancellationToken cancellationToken);

    Task StopSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    Task DeleteSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<RunnerGitHubRepositoryList> ListGitHubRepositoriesAsync(CancellationToken cancellationToken);

    // The GitHub token owner's contribution calendar. Throws GitHubUnavailableException when GitHub refuses.
    Task<RunnerGitHubContributions> GetGitHubContributionsAsync(CancellationToken cancellationToken);

    Task<WebSocket> ConnectTerminalAsync(Guid sessionId, int columns, int rows, CancellationToken cancellationToken);

    // One TCP connection to the port inside the session, as raw bytes over a WebSocket.
    Task<WebSocket> ConnectPortAsync(Guid sessionId, int port, CancellationToken cancellationToken);
}
