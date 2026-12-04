using System.ComponentModel.DataAnnotations;

namespace Anvil.Api.Runner;

public sealed class RunnerOptions
{
    public const string SectionName = "Runner";

    [Required]
    [Url]
    public string BaseUrl { get; init; } = string.Empty;

    [Required]
    [MinLength(32)]
    public string ApiKey { get; init; } = string.Empty;
}
