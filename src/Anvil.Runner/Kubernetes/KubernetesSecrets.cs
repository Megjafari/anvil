using System.Text;
using System.Text.Json;
using k8s;
using k8s.Autorest;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

// The Secrets the runner owns in the session namespace, read and written key by key.
internal static class KubernetesSecrets
{
    public static async Task<Dictionary<string, string>> ReadAsync(
        IKubernetes kubernetes,
        string name,
        string @namespace,
        CancellationToken cancellationToken)
    {
        try
        {
            var secret = await kubernetes.CoreV1.ReadNamespacedSecretAsync(name, @namespace, cancellationToken: cancellationToken);
            return (secret.Data ?? new Dictionary<string, byte[]>())
                .Where(entry => entry.Value is { Length: > 0 })
                .ToDictionary(entry => entry.Key, entry => Encoding.UTF8.GetString(entry.Value));
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            return [];
        }
    }

    public static async Task WriteAsync(
        IKubernetes kubernetes,
        string name,
        string @namespace,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        var data = values.ToDictionary(entry => entry.Key, entry => Encoding.UTF8.GetBytes(entry.Value));
        try
        {
            var patch = JsonSerializer.Serialize(new { data = data.ToDictionary(entry => entry.Key, entry => Convert.ToBase64String(entry.Value)) });
            await kubernetes.CoreV1.PatchNamespacedSecretAsync(
                new V1Patch(patch, V1Patch.PatchType.MergePatch), name, @namespace, cancellationToken: cancellationToken);
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            await kubernetes.CoreV1.CreateNamespacedSecretAsync(
                new V1Secret { Metadata = new V1ObjectMeta { Name = name }, Data = data },
                @namespace,
                cancellationToken: cancellationToken);
        }
    }
}
