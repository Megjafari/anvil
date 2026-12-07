using Anvil.Runner.Sessions;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

internal static class PodStates
{
    public static SessionState FromPod(V1Pod pod) => pod.Status?.Phase switch
    {
        "Pending" => SessionState.Starting,
        "Running" => IsAgentRunning(pod) ? SessionState.Running : SessionState.Starting,
        _ => SessionState.Exited,
    };

    public static bool IsFinished(V1Pod pod) => pod.Status?.Phase is "Succeeded" or "Failed";

    public static bool IsDeleting(V1Pod pod) => pod.Metadata?.DeletionTimestamp is not null;

    private static bool IsAgentRunning(V1Pod pod) =>
        pod.Status?.ContainerStatuses?.Any(status => status.State?.Running is not null) == true;
}
