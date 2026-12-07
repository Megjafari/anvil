using System.Net.WebSockets;
using Anvil.Runner.Terminal;
using k8s.Autorest;

namespace Anvil.Runner.Kubernetes;

internal sealed class KubernetesTerminalConnection(
    PodStream stream,
    TerminalClient client,
    PodCommand command,
    ILogger logger) : ITerminalConnection
{
    private const int MaximumDetachOutput = 1024;

    public Task<int> ReadAsync(byte[] buffer, CancellationToken cancellationToken) =>
        stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

    public Task WriteAsync(ReadOnlyMemory<byte> input, CancellationToken cancellationToken) =>
        stream.WriteAsync(input, cancellationToken);

    public Task ResizeAsync(TerminalSize size, CancellationToken cancellationToken) =>
        stream.ResizeAsync(size, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        stream.Dispose();
        await DetachClientAsync();
    }

    private async Task DetachClientAsync()
    {
        try
        {
            await command.ReadOutputAsync(
                client.SessionName,
                client.DetachCommand(),
                MaximumDetachOutput,
                CancellationToken.None);
        }
        catch (Exception exception) when (exception is HttpOperationException or WebSocketException or TimeoutException)
        {
            logger.LogWarning(exception, "Could not detach terminal client from {Pod}", client.SessionName);
        }
    }
}
