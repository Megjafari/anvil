using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using Anvil.Api.Repositories;
using Anvil.Api.Sessions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Runner;

public sealed class RunnerClient(HttpClient http, IOptions<RunnerOptions> options) : IRunnerClient
{
    public const string ApiKeyHeader = "X-Anvil-Runner-Key";

    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(11);

    private readonly RunnerOptions _options = options.Value;

    public async Task StartSessionAsync(Guid sessionId, string cloneUrl, Toolchain toolchain, CancellationToken cancellationToken)
    {
        using var response = await http.PutAsJsonAsync(
            SessionPath(sessionId),
            new { cloneUrl, toolchain = toolchain.ToString() },
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
            throw new SessionStartFailedException(problem?.Detail ?? "The runner could not start the session.");
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<RunnerSession>> ListSessionsAsync(CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<List<RunnerSession>>("/sessions", cancellationToken) ?? [];

    public async Task<RunnerGitHubRepositoryList> ListGitHubRepositoriesAsync(CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync("/github/repositories", cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadGateway)
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
            throw new GitHubUnavailableException(problem?.Detail ?? "GitHub could not be reached.");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RunnerGitHubRepositoryList>(cancellationToken)
            ?? throw new GitHubUnavailableException("The runner sent no repositories.");
    }

    public Task<RunnerDiff?> FindDiffAsync(Guid sessionId, CancellationToken cancellationToken) =>
        GetOrNullAsync<RunnerDiff>($"{SessionPath(sessionId)}/diff", cancellationToken);

    public Task<RunnerGitResult?> ChangeFilesAsync(
        Guid sessionId,
        FileAction action,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken) =>
        PostAsync<RunnerGitResult>($"{SessionPath(sessionId)}/files", new { action = action.ToString(), paths }, cancellationToken);

    public Task<RunnerGitResult?> CommitAsync(Guid sessionId, string message, CancellationToken cancellationToken) =>
        PostAsync<RunnerGitResult>($"{SessionPath(sessionId)}/commit", new { message }, cancellationToken);

    public Task<RunnerPushResult?> PushAsync(Guid sessionId, CancellationToken cancellationToken) =>
        PostAsync<RunnerPushResult>($"{SessionPath(sessionId)}/push", new { }, cancellationToken);

    public async Task<RunnerStartedRun?> StartRunAsync(Guid sessionId, string name, string command, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync($"{SessionPath(sessionId)}/runs", new { name, command }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return new RunnerStartedRun(null);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RunnerStartedRun>(cancellationToken);
    }

    public async Task<IReadOnlyList<RunnerRun>?> ListRunsAsync(Guid sessionId, CancellationToken cancellationToken) =>
        await GetOrNullAsync<List<RunnerRun>>($"{SessionPath(sessionId)}/runs", cancellationToken);

    public Task<RunnerRunOutput?> FindRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken) =>
        GetOrNullAsync<RunnerRunOutput>($"{SessionPath(sessionId)}/runs/{runId:N}", cancellationToken);

    public async Task<bool> StopRunAsync(Guid sessionId, Guid runId, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsync($"{SessionPath(sessionId)}/runs/{runId:N}/stop", null, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    private async Task<T?> GetOrNullAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await http.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    // Null when the session is not running.
    private async Task<T?> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    public async Task<bool> SendInputAsync(Guid sessionId, string text, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync($"{SessionPath(sessionId)}/input", new { text }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    public Task StopSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        SendIgnoringNotFoundAsync(HttpMethod.Post, $"{SessionPath(sessionId)}/stop", cancellationToken);

    public Task DeleteSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        SendIgnoringNotFoundAsync(HttpMethod.Delete, SessionPath(sessionId), cancellationToken);

    public Task<WebSocket> ConnectTerminalAsync(
        Guid sessionId,
        int columns,
        int rows,
        CancellationToken cancellationToken) =>
        ConnectAsync(WebSocketUri($"{SessionPath(sessionId)}/terminal", $"columns={columns}&rows={rows}"), cancellationToken);

    public Task<WebSocket> ConnectPortAsync(Guid sessionId, int port, CancellationToken cancellationToken) =>
        ConnectAsync(WebSocketUri($"{SessionPath(sessionId)}/ports/{port}", string.Empty), cancellationToken);

    private async Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader(ApiKeyHeader, _options.ApiKey);
        try
        {
            await socket.ConnectAsync(uri, cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async Task SendIgnoringNotFoundAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    private Uri WebSocketUri(string path, string query)
    {
        var builder = new UriBuilder(new Uri(new Uri(_options.BaseUrl), path))
        {
            Query = query,
        };
        builder.Scheme = builder.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
        return builder.Uri;
    }

    private static string SessionPath(Guid sessionId) => $"/sessions/{sessionId:N}";
}
