using System.Text;
using System.Text.Json;
using Anvil.Runner.Credentials;
using k8s;
using k8s.Autorest;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Kubernetes;

// The tokens live in the Secret the session pods already read (Kubernetes:CredentialsSecret), which the runner owns.
public sealed class KubernetesCredentialStore(IKubernetes kubernetes, IOptions<KubernetesSessionOptions> options)
    : ICredentialStore
{
    private string Namespace => options.Value.Namespace;

    private string? SecretName => string.IsNullOrWhiteSpace(options.Value.CredentialsSecret) ? null : options.Value.CredentialsSecret;

    public static string KeyOf(CredentialKind kind) => kind switch
    {
        CredentialKind.ClaudeCode => "CLAUDE_CODE_OAUTH_TOKEN",
        CredentialKind.GitHub => "GITHUB_TOKEN",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public async Task<string?> GetAsync(CredentialKind kind, CancellationToken cancellationToken) =>
        (await ReadAsync(cancellationToken)).GetValueOrDefault(KeyOf(kind));

    public async Task<CredentialStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var values = await ReadAsync(cancellationToken);
        return new CredentialStatus(
            SecretName is not null,
            values.ContainsKey(KeyOf(CredentialKind.ClaudeCode)),
            values.ContainsKey(KeyOf(CredentialKind.GitHub)));
    }

    public async Task SetAsync(CredentialKind kind, string value, CancellationToken cancellationToken)
    {
        var name = SecretName ?? throw new InvalidOperationException("The runner has no Kubernetes:CredentialsSecret to keep tokens in.");
        var data = new Dictionary<string, byte[]> { [KeyOf(kind)] = Encoding.UTF8.GetBytes(value) };
        try
        {
            var patch = JsonSerializer.Serialize(new { data = data.ToDictionary(entry => entry.Key, entry => Convert.ToBase64String(entry.Value)) });
            await kubernetes.CoreV1.PatchNamespacedSecretAsync(
                new V1Patch(patch, V1Patch.PatchType.MergePatch), name, Namespace, cancellationToken: cancellationToken);
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            await kubernetes.CoreV1.CreateNamespacedSecretAsync(
                new V1Secret { Metadata = new V1ObjectMeta { Name = name }, Data = data },
                Namespace,
                cancellationToken: cancellationToken);
        }
    }

    private async Task<Dictionary<string, string>> ReadAsync(CancellationToken cancellationToken)
    {
        if (SecretName is not { } name)
        {
            return [];
        }

        try
        {
            var secret = await kubernetes.CoreV1.ReadNamespacedSecretAsync(name, Namespace, cancellationToken: cancellationToken);
            return (secret.Data ?? new Dictionary<string, byte[]>())
                .Where(entry => entry.Value is { Length: > 0 })
                .ToDictionary(entry => entry.Key, entry => Encoding.UTF8.GetString(entry.Value));
        }
        catch (HttpOperationException exception) when (KubernetesErrors.IsNotFound(exception))
        {
            return [];
        }
    }
}
