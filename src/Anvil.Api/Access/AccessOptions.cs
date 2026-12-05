namespace Anvil.Api.Access;

public sealed class AccessOptions
{
    public const string SectionName = "Access";

    public string? AllowedUsers { get; init; }

    public IReadOnlySet<string> AllowedLogins =>
        (AllowedUsers ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool IsRestricted => AllowedLogins.Count > 0;
}
