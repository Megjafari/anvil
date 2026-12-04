using System.ComponentModel.DataAnnotations;

namespace Anvil.Runner.Docker;

public sealed class SessionContainerOptions
{
    public const string SectionName = "SessionContainers";

    [Required]
    public string Image { get; init; } = string.Empty;

    [Required]
    public string Network { get; init; } = string.Empty;

    [Required]
    public string MirrorVolume { get; init; } = string.Empty;

    [Range(256L * 1024 * 1024, long.MaxValue)]
    public long MemoryBytes { get; init; }

    [Range(0.1, 64)]
    public double Cpus { get; init; }

    [Range(64, 100_000)]
    public long PidsLimit { get; init; }

    [Range(16L * 1024 * 1024, long.MaxValue)]
    public long TmpSizeBytes { get; init; }

    public string? ClaudeCodeToken { get; init; }

    public string? GitHubToken { get; init; }
}
