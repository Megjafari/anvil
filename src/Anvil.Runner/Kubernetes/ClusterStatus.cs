using System.Text.Json;
using k8s;
using k8s.Autorest;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

// HasArgoCd is false when the cluster has no Argo CD Application resource.
public sealed record ClusterStatus(bool HasArgoCd, IReadOnlyList<ArgoCdApplication> Applications, IReadOnlyList<DeploymentStatus> Deployments);

// Sync is Argo CD's own word, such as Synced or OutOfSync, and Health too, such as Healthy, Progressing or Degraded.
public sealed record ArgoCdApplication(string Namespace, string Name, string? Project, string? Sync, string? Health);

public sealed record DeploymentStatus(string Namespace, string Name, int Ready, int Desired, IReadOnlyList<string> Images);

// Reads only: the runner's ClusterRole may list deployments and Argo CD applications, nothing more.
public sealed class ClusterReader(IKubernetes kubernetes)
{
    public async Task<ClusterStatus> ReadAsync(CancellationToken cancellationToken)
    {
        var deployments = await kubernetes.AppsV1.ListDeploymentForAllNamespacesAsync(cancellationToken: cancellationToken);
        var applications = await ListApplicationsAsync(cancellationToken);
        return new ClusterStatus(
            applications is not null,
            applications ?? [],
            [.. deployments.Items.Select(ToStatus).OrderBy(deployment => deployment.Ready >= deployment.Desired).ThenBy(deployment => deployment.Namespace).ThenBy(deployment => deployment.Name)]);
    }

    public static DeploymentStatus ToStatus(V1Deployment deployment) => new(
        deployment.Metadata.NamespaceProperty,
        deployment.Metadata.Name,
        deployment.Status?.ReadyReplicas ?? 0,
        deployment.Spec?.Replicas ?? 1,
        [.. deployment.Spec?.Template?.Spec?.Containers?.Select(container => container.Image) ?? []]);

    public static List<ArgoCdApplication> ParseApplications(JsonElement list) =>
        [.. (list.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array ? items.EnumerateArray() : Enumerable.Empty<JsonElement>())
            .Select(item => new ArgoCdApplication(
                Text(item, "metadata", "namespace") ?? "",
                Text(item, "metadata", "name") ?? "",
                Text(item, "spec", "project"),
                Text(item, "status", "sync", "status"),
                Text(item, "status", "health", "status")))
            .OrderBy(application => application.Health == "Healthy" && application.Sync == "Synced")
            .ThenBy(application => application.Name)];

    // Null when the cluster has no Argo CD.
    private async Task<List<ArgoCdApplication>?> ListApplicationsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var list = await kubernetes.CustomObjects.ListClusterCustomObjectAsync(
                "argoproj.io",
                "v1alpha1",
                "applications",
                cancellationToken: cancellationToken);
            return ParseApplications(list is JsonElement element ? element : JsonSerializer.SerializeToElement(list));
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
            {
                return null;
            }
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }
}
