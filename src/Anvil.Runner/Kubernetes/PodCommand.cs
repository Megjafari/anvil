using System.Text;
using k8s;

namespace Anvil.Runner.Kubernetes;

public sealed class PodCommand(IKubernetes kubernetes, SessionPodSpecification specification)
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    public async Task<string?> ReadOutputAsync(
        string podName,
        IReadOnlyList<string> command,
        int maximumBytes,
        CancellationToken cancellationToken,
        TimeSpan? timeLimit = null)
    {
        var limit = timeLimit ?? DefaultTimeout;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limit);
        try
        {
            var socket = await kubernetes.WebSocketNamespacedPodExecAsync(
                podName,
                specification.Namespace,
                command,
                SessionPodSpecification.ContainerName,
                stderr: false,
                stdin: false,
                stdout: true,
                tty: false,
                cancellationToken: timeout.Token);
            using var stream = new PodStream(socket);
            return await ReadBoundedAsync(stream, maximumBytes, timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"A command in pod {podName} took longer than {limit.TotalSeconds} seconds.", exception);
        }
    }

    private static async Task<string?> ReadBoundedAsync(PodStream stream, int maximumBytes, CancellationToken cancellationToken)
    {
        var buffer = new byte[maximumBytes + 1];
        var total = 0;
        int read;
        while (total < buffer.Length
            && (read = await stream.ReadAsync(buffer, total, buffer.Length - total, cancellationToken)) > 0)
        {
            total += read;
        }

        return total > maximumBytes ? null : Encoding.UTF8.GetString(buffer, 0, total);
    }
}
