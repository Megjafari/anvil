using System.Collections.Concurrent;
using System.Threading.Channels;
using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;

namespace Anvil.Runner.Tests.Terminal;

internal sealed class EchoTerminalAttacher : ITerminalAttacher
{
    private readonly ConcurrentDictionary<SessionId, EchoTerminal> _terminals = new();

    public void AddSession(SessionId id) => _terminals[id] = new EchoTerminal();

    public EchoTerminal TerminalFor(SessionId id) => _terminals[id];

    public Task<ITerminalConnection?> AttachAsync(SessionId id, TerminalSize size, CancellationToken cancellationToken)
    {
        if (!_terminals.TryGetValue(id, out var terminal))
        {
            return Task.FromResult<ITerminalConnection?>(null);
        }

        terminal.Sizes.Enqueue(size);
        return Task.FromResult<ITerminalConnection?>(terminal);
    }
}

internal sealed class EchoTerminal : ITerminalConnection
{
    private readonly Channel<byte[]> _output = Channel.CreateUnbounded<byte[]>();
    private readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ConcurrentQueue<TerminalSize> Sizes { get; } = new();

    public Task Disposed => _disposed.Task;

    public async Task<int> ReadAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        if (!await _output.Reader.WaitToReadAsync(cancellationToken))
        {
            return 0;
        }

        var chunk = await _output.Reader.ReadAsync(cancellationToken);
        chunk.CopyTo(buffer, 0);
        return chunk.Length;
    }

    public Task WriteAsync(ReadOnlyMemory<byte> input, CancellationToken cancellationToken) =>
        _output.Writer.WriteAsync(input.ToArray(), cancellationToken).AsTask();

    public Task ResizeAsync(TerminalSize size, CancellationToken cancellationToken)
    {
        Sizes.Enqueue(size);
        return Task.CompletedTask;
    }

    public void EndOutput() => _output.Writer.TryComplete();

    public ValueTask DisposeAsync()
    {
        _disposed.TrySetResult();
        return ValueTask.CompletedTask;
    }
}
