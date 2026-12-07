using Anvil.Runner.Sessions;
using k8s;
using k8s.Autorest;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

public sealed class SessionPods(IKubernetes kubernetes, SessionPodSpecification specification)
{
    private static readonly TimeSpan RemovalTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    public async Task<V1Pod?> FindAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            return await kubernetes.CoreV1.ReadNamespacedPodAsync(name, specification.Namespace, cancellationToken: cancellationToken);
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            return null;
        }
    }

    public async Task<IList<V1Pod>> ListAsync(string labelSelector, CancellationToken cancellationToken)
    {
        var pods = await kubernetes.CoreV1.ListNamespacedPodAsync(
            specification.Namespace,
            labelSelector: labelSelector,
            cancellationToken: cancellationToken);
        return pods.Items;
    }

    public Task<V1Pod> CreateAsync(V1Pod pod, CancellationToken cancellationToken) =>
        kubernetes.CoreV1.CreateNamespacedPodAsync(pod, specification.Namespace, cancellationToken: cancellationToken);

    public async Task<bool> RemoveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await kubernetes.CoreV1.DeleteNamespacedPodAsync(
                name,
                specification.Namespace,
                new V1DeleteOptions { GracePeriodSeconds = 0 },
                cancellationToken: cancellationToken);
            return true;
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            return false;
        }
    }

    public async Task RemoveAndWaitAsync(string name, CancellationToken cancellationToken)
    {
        await RemoveAsync(name, cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RemovalTimeout);
        try
        {
            while (await FindAsync(name, timeout.Token) is not null)
            {
                await Task.Delay(PollInterval, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Pod {name} was not removed within {RemovalTimeout.TotalMinutes} minutes.");
        }
    }

    public static SessionId SessionIdOf(V1Pod pod) =>
        pod.Metadata?.Labels is { } labels
        && labels.TryGetValue(SessionNaming.SessionLabel, out var label)
        && SessionId.TryParse(label, out var id)
            ? id
            : throw new InvalidOperationException($"Pod {pod.Metadata?.Name} has no valid session label.");
}
