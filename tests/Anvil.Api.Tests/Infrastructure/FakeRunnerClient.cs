using System.Collections.Concurrent;
using System.Net.WebSockets;
using Anvil.Api.Runner;

namespace Anvil.Api.Tests.Infrastructure;

internal sealed class FakeRunnerClient : IRunnerClient
{
    public ConcurrentQueue<(string Operation, Guid SessionId)> Calls { get; } = new();

    public ConcurrentDictionary<Guid, string> CloneUrls { get; } = new();

    public bool FailStarts { get; set; }

    public string? CheckoutFailure { get; set; }

    public Func<Guid, int, int, CancellationToken, Task<WebSocket>>? TerminalFactory { get; set; }

    public Task StartSessionAsync(Guid sessionId, string cloneUrl, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("start", sessionId));
        CloneUrls[sessionId] = cloneUrl;

        if (FailStarts)
        {
            return Task.FromException(new HttpRequestException("runner unavailable"));
        }

        return CheckoutFailure is { } reason
            ? Task.FromException(new SessionStartFailedException(reason))
            : Task.CompletedTask;
    }

    public Task StopSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("stop", sessionId));
        return Task.CompletedTask;
    }

    public Task DeleteSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        Calls.Enqueue(("delete", sessionId));
        return Task.CompletedTask;
    }

    public Task<WebSocket> ConnectTerminalAsync(Guid sessionId, int columns, int rows, CancellationToken cancellationToken) =>
        TerminalFactory is { } factory
            ? factory(sessionId, columns, rows, cancellationToken)
            : Task.FromException<WebSocket>(new WebSocketException("No terminal configured."));
}
