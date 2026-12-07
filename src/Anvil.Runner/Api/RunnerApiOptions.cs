using System.ComponentModel.DataAnnotations;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Api;

public sealed class RunnerApiOptions
{
    public const string SectionName = "Runner";

    [Required]
    [MinLength(32)]
    public string ApiKey { get; init; } = string.Empty;

    public SessionRuntimeKind Runtime { get; init; } = SessionRuntimeKind.Docker;
}
