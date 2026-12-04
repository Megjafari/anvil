using System.Runtime.InteropServices;
using Anvil.Runner.Terminal;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

internal sealed class DockerTerminalConnection(
    IDockerClient docker,
    TerminalClient client,
    string execId,
    MultiplexedStream stream,
    ILogger logger) : ITerminalConnection
{
    private static readonly TimeSpan DetachTimeout = TimeSpan.FromSeconds(5);

    public async Task<int> ReadAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        var result = await stream.ReadOutputAsync(buffer, 0, buffer.Length, cancellationToken);
        return result.EOF ? 0 : result.Count;
    }

    public Task WriteAsync(ReadOnlyMemory<byte> input, CancellationToken cancellationToken)
    {
        var segment = MemoryMarshal.TryGetArray(input, out var array)
            ? array
            : new ArraySegment<byte>(input.ToArray());
        return stream.WriteAsync(segment.Array!, segment.Offset, segment.Count, cancellationToken);
    }

    public Task ResizeAsync(TerminalSize size, CancellationToken cancellationToken) =>
        docker.Exec.ResizeExecTtyAsync(
            execId,
            new ContainerResizeParameters { Width = size.Columns, Height = size.Rows },
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        stream.Dispose();
        await DetachClientAsync();
    }

    private async Task DetachClientAsync()
    {
        using var timeout = new CancellationTokenSource(DetachTimeout);
        try
        {
            var exec = await docker.Exec.CreateContainerExecAsync(
                client.ContainerName,
                new ContainerExecCreateParameters { Cmd = client.DetachCommand() },
                timeout.Token);
            using var detach = await docker.Exec.StartContainerExecAsync(
                exec.ID,
                new ContainerExecStartParameters(),
                timeout.Token);
            await detach.ReadOutputToEndAsync(timeout.Token);
        }
        catch (Exception exception) when (exception is DockerApiException or OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not detach terminal client from {Container}", client.ContainerName);
        }
    }
}
