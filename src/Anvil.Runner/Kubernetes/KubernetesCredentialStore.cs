using Anvil.Runner.Credentials;
using k8s;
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

    public Task SetAsync(CredentialKind kind, string value, CancellationToken cancellationToken)
    {
        var name = SecretName ?? throw new InvalidOperationException("The runner has no Kubernetes:CredentialsSecret to keep tokens in.");
        return KubernetesSecrets.WriteAsync(kubernetes, name, Namespace, new Dictionary<string, string> { [KeyOf(kind)] = value }, cancellationToken);
    }

    private Task<Dictionary<string, string>> ReadAsync(CancellationToken cancellationToken) =>
        SecretName is { } name ? KubernetesSecrets.ReadAsync(kubernetes, name, Namespace, cancellationToken) : Task.FromResult(new Dictionary<string, string>());
}
