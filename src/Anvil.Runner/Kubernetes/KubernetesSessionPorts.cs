using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;
using k8s;

namespace Anvil.Runner.Kubernetes;

public sealed class KubernetesSessionPorts(
    IKubernetes kubernetes,
    SessionPodSpecification specification,
    SessionPods pods) : ISessionPorts
{
    public async Task<Stream?> ConnectAsync(SessionId id, int port, CancellationToken cancellationToken)
    {
        var name = SessionNaming.SessionName(id);
        var pod = await pods.FindAsync(name, cancellationToken);
        if (pod is null || PodStates.IsDeleting(pod) || PodStates.FromPod(pod) != SessionState.Running)
        {
            return null;
        }

        var socket = await kubernetes.WebSocketNamespacedPodExecAsync(
            name,
            specification.Namespace,
            PortCommand.For(port),
            SessionPodSpecification.ContainerName,
            stderr: false,
            stdin: true,
            stdout: true,
            tty: false,
            cancellationToken: cancellationToken);
        var stream = new PodStream(socket);

        return new ExecStream(
            stream.ReadAsync,
            (buffer, offset, count, token) => stream.WriteAsync(buffer.AsMemory(offset, count), token),
            stream);
    }
}
