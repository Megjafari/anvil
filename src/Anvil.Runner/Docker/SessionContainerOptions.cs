using System.ComponentModel.DataAnnotations;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

public sealed class SessionContainerOptions : IValidatableObject
{
    public const string SectionName = "SessionContainers";

    [Required]
    public string Image { get; init; } = string.Empty;

    // The images with a toolchain; one that is not set cannot be chosen.
    public ToolchainImageOptions ToolchainImages { get; init; } = new();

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

    public string? GitName { get; init; }

    public string? GitEmail { get; init; }

    // Null when this runner has no image for the toolchain.
    public string? ImageFor(Toolchain toolchain)
    {
        var image = toolchain switch
        {
            Toolchain.DotNet => ToolchainImages.DotNet,
            Toolchain.Node => ToolchainImages.Node,
            Toolchain.Full => ToolchainImages.Full,
            _ => Image,
        };
        return string.IsNullOrWhiteSpace(image) ? null : image;
    }

    public bool HasGitIdentity => !string.IsNullOrWhiteSpace(GitName) && !string.IsNullOrWhiteSpace(GitEmail);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(GitName) != string.IsNullOrWhiteSpace(GitEmail))
        {
            yield return new ValidationResult("Set both the git name and the git email, or neither.", [nameof(GitName), nameof(GitEmail)]);
        }

        if (HasGitIdentity && !new EmailAddressAttribute().IsValid(GitEmail))
        {
            yield return new ValidationResult("The git email is not an email address.", [nameof(GitEmail)]);
        }
    }
}

public sealed class ToolchainImageOptions
{
    public string? DotNet { get; init; }

    public string? Node { get; init; }

    public string? Full { get; init; }
}
