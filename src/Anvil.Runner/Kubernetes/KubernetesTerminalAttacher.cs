using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;
using k8s;

namespace Anvil.Runner.Kubernetes;

public sealed class KubernetesTerminalAttacher(
    IKubernetes kubernetes,
    SessionPodSpecification specification,
    SessionPods pods,
    PodCommand command,
    ILogger<KubernetesTerminalAttacher> logger) : ITerminalAttacher
{
    public async Task<ITerminalConnection?> AttachAsync(SessionId id, TerminalSize size, CancellationToken cancellationToken)
    {
        var client = new TerminalClient(id);
        var pod = await pods.FindAsync(client.SessionName, cancellationToken);
        if (pod is null || PodStates.IsDeleting(pod) || PodStates.FromPod(pod) != SessionState.Running)
        {
            return null;
        }

        var socket = await kubernetes.WebSocketNamespacedPodExecAsync(
            client.SessionName,
            specification.Namespace,
            client.AttachCommand(),
            SessionPodSpecification.ContainerName,
            stderr: false,
            stdin: true,
            stdout: true,
            tty: true,
            cancellationToken: cancellationToken);

        var connection = new KubernetesTerminalConnection(
            new PodStream(socket),
            client,
            command,
            logger);
        await connection.ResizeAsync(size, cancellationToken);
        return connection;
    }
}
