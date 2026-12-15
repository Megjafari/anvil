using System.ComponentModel.DataAnnotations;

namespace Anvil.Runner.Kubernetes;

public sealed class KubernetesSessionOptions : IValidatableObject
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

    // Where the Telegram bot token and user id set in the app are kept. Without it they come from the API's environment.
    public string? TelegramSecret { get; init; }

    // What the scheduler reserves; a session may still use up to SessionContainers:Cpus when the node has room.
    [Range(0.01, double.MaxValue)]
    public double CpuRequest { get; init; } = 0.5;

    // The RuntimeClass session pods run with, such as "kata". Checkout pods keep the cluster's default runtime.
    public string? RuntimeClass { get; init; }

    // With an image here, every session gets a Docker daemon of its own next to it. The daemon runs privileged, which
    // is only safe when the pod is a VM of its own, so this needs RuntimeClass.
    public string? DockerImage { get; init; }

    // Size of the disk image the daemon keeps its images and containers on. It is sparse: the node only spends what
    // the session actually stores.
    [Range(1024L * 1024 * 1024, long.MaxValue)]
    public long DockerStorageBytes { get; init; } = 10L * 1024 * 1024 * 1024;

    // Memory limit of the daemon, which includes the containers it runs.
    [Range(256L * 1024 * 1024, long.MaxValue)]
    public long DockerMemoryBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    public bool HasDocker => !string.IsNullOrWhiteSpace(DockerImage);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HasDocker && string.IsNullOrWhiteSpace(RuntimeClass))
        {
            yield return new ValidationResult(
                "Kubernetes:DockerImage needs Kubernetes:RuntimeClass, such as kata: the daemon runs privileged.",
                [nameof(DockerImage), nameof(RuntimeClass)]);
        }
    }
}
