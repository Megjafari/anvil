using System.ComponentModel.DataAnnotations;

namespace Anvil.Runner.Kubernetes;

public sealed class KubernetesSessionOptions
{
    public const string SectionName = "Kubernetes";

    [Required]
    [RegularExpression("^[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?$")]
    public string Namespace { get; init; } = string.Empty;

    [Required]
    public string MirrorClaim { get; init; } = string.Empty;

    public string? StorageClass { get; init; }

    [Range(1024L * 1024 * 1024, long.MaxValue)]
    public long HomeStorageBytes { get; init; }

    [Range(1024L * 1024 * 1024, long.MaxValue)]
    public long WorkspaceStorageBytes { get; init; }

    public string? CredentialsSecret { get; init; }

    // What the scheduler reserves; a session may still use up to SessionContainers:Cpus when the node has room.
    [Range(0.01, double.MaxValue)]
    public double CpuRequest { get; init; } = 0.5;
}
