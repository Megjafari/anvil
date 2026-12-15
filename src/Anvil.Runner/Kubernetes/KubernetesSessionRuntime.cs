using Anvil.Runner.Sessions;
using k8s;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

public sealed class KubernetesSessionRuntime(
    IKubernetes kubernetes,
    SessionPodSpecification specification,
    SessionPods pods,
    PodCheckout checkout,
    PodActivityReader activities,
    PodCommand commands) : ISessionRuntime
{
    public async Task<Session> StartAsync(
        SessionId id,
        RepositoryUrl repository,
        string image,
        SessionLimits limits,
        CancellationToken cancellationToken)
    {
        var name = SessionNaming.SessionName(id);
        var pod = await pods.FindAsync(name, cancellationToken);
        if (pod is not null && (PodStates.IsFinished(pod) || PodStates.IsDeleting(pod)))
        {
            await pods.RemoveAndWaitAsync(name, cancellationToken);
            pod = null;
        }

        if (pod is null)
        {
            await CreateClaimsAsync(id, cancellationToken);
            await checkout.CheckOutAsync(id, repository, cancellationToken);
            await pods.CreateAsync(specification.DescribeSession(id, image, limits), cancellationToken);
        }

        return await FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Session {id} disappeared right after it was started.");
    }

    public async Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken)
    {
        var listed = await pods.ListAsync(SessionNaming.SessionLabel, cancellationToken);
        var sessions = await Task.WhenAll(listed
            .Where(pod => !PodStates.IsDeleting(pod))
            .Select(pod => ToSessionAsync(pod, cancellationToken)));
        return [.. sessions.OrderBy(session => session.CreatedAt)];
    }

    public async Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken)
    {
        var pod = await pods.FindAsync(SessionNaming.SessionName(id), cancellationToken);
        return pod is null || PodStates.IsDeleting(pod) ? null : await ToSessionAsync(pod, cancellationToken);
    }

    public async Task<string?> ReadCommandOutputAsync(
        SessionId id,
        IList<string> command,
        int maximumBytes,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var name = SessionNaming.SessionName(id);
        var pod = await pods.FindAsync(name, cancellationToken);
        if (pod is null || PodStates.IsDeleting(pod) || PodStates.FromPod(pod) != SessionState.Running)
        {
            return null;
        }

        return await commands.ReadOutputAsync(name, [.. command], maximumBytes, cancellationToken, timeout);
    }

    public Task<bool> StopAsync(SessionId id, CancellationToken cancellationToken) =>
        pods.RemoveAsync(SessionNaming.SessionName(id), cancellationToken);

    public async Task<bool> DeleteAsync(SessionId id, CancellationToken cancellationToken)
    {
        var stopped = await StopAsync(id, cancellationToken);
        await pods.RemoveAsync(SessionNaming.CheckoutName(id), cancellationToken);
        var claims = await ListClaimsAsync(id, cancellationToken);
        foreach (var claim in claims)
        {
            await kubernetes.CoreV1.DeleteNamespacedPersistentVolumeClaimAsync(
                claim.Metadata.Name,
                specification.Namespace,
                cancellationToken: cancellationToken);
        }

        return stopped || claims.Count > 0;
    }

    private async Task CreateClaimsAsync(SessionId id, CancellationToken cancellationToken)
    {
        var existing = (await ListClaimsAsync(id, cancellationToken)).Select(claim => claim.Metadata.Name).ToHashSet();
        foreach (var claim in specification.DescribeClaims(id).Where(claim => !existing.Contains(claim.Metadata.Name)))
        {
            await kubernetes.CoreV1.CreateNamespacedPersistentVolumeClaimAsync(
                claim,
                specification.Namespace,
                cancellationToken: cancellationToken);
        }
    }

    private async Task<IList<V1PersistentVolumeClaim>> ListClaimsAsync(SessionId id, CancellationToken cancellationToken)
    {
        var claims = await kubernetes.CoreV1.ListNamespacedPersistentVolumeClaimAsync(
            specification.Namespace,
            labelSelector: $"{SessionNaming.SessionLabel}={id}",
            cancellationToken: cancellationToken);
        return claims.Items;
    }

    private async Task<Session> ToSessionAsync(V1Pod pod, CancellationToken cancellationToken)
    {
        var state = PodStates.FromPod(pod);
        var (activity, title) = state == SessionState.Running
            ? await activities.ReadAsync(pod.Metadata.Name, cancellationToken)
            : (null, null);

        return new Session(
            SessionPods.SessionIdOf(pod),
            state,
            new DateTimeOffset(pod.Metadata.CreationTimestamp?.ToUniversalTime()
                ?? throw new InvalidOperationException($"Pod {pod.Metadata.Name} has no creation time.")),
            activity,
            title,
            pod.Status?.ContainerStatuses?.FirstOrDefault(status => status.Name == SessionPodSpecification.ContainerName)?.ImageID);
    }
}
