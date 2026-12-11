using System.Collections.Concurrent;
using System.IO.Pipelines;
using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Ports;

// Every port of a known session echoes what it is sent.
internal sealed class EchoPorts : ISessionPorts
{
    private readonly ConcurrentDictionary<SessionId, bool> _sessions = new();

    public ConcurrentQueue<int> Ports { get; } = new();

    public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void AddSession(SessionId id) => _sessions[id] = true;

    public Task<Stream?> ConnectAsync(SessionId id, int port, CancellationToken cancellationToken)
    {
        if (!_sessions.ContainsKey(id))
        {
            return Task.FromResult<Stream?>(null);
        }

        Ports.Enqueue(port);
        var pipe = new Pipe();
        var output = pipe.Reader.AsStream();
        var input = pipe.Writer.AsStream();
        return Task.FromResult<Stream?>(new ExecStream(
            output.ReadAsync,
            input.WriteAsync,
            new Release(() =>
            {
                pipe.Writer.Complete();
                Released.TrySetResult();
            })));
    }

    private sealed class Release(Action release) : IDisposable
    {
        public void Dispose() => release();
    }
}
