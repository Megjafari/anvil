namespace Anvil.Api.Repositories;

// What can change after a repository is registered; a field left out keeps its value.
public sealed record RepositoryChanges(string? Name, Toolchain? Toolchain)
{
    public Dictionary<string, string[]> Validate() =>
        Name is not null && !RepositoryDefinition.IsValidName(Name)
            ? new Dictionary<string, string[]> { [nameof(Name)] = [RepositoryDefinition.NameError] }
            : [];
}
