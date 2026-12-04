namespace Anvil.Runner.Terminal;

public interface ITerminalConnection : IAsyncDisposable
{
    Task<int> ReadAsync(byte[] buffer, CancellationToken cancellationToken);

    Task WriteAsync(ReadOnlyMemory<byte> input, CancellationToken cancellationToken);

    Task ResizeAsync(TerminalSize size, CancellationToken cancellationToken);
}
