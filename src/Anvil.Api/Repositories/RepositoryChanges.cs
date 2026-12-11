namespace Anvil.Api.Repositories;

// What can change after a repository is registered. A field left out keeps its value; an empty command removes it.
public sealed record RepositoryChanges(
    string? Name = null,
    Toolchain? Toolchain = null,
    string? BuildCommand = null,
    string? TestCommand = null)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (Name is not null && !RepositoryDefinition.IsValidName(Name))
        {
            errors[nameof(Name)] = [RepositoryDefinition.NameError];
        }

        RepositoryDefinition.AddCommandErrors(errors, nameof(BuildCommand), BuildCommand);
        RepositoryDefinition.AddCommandErrors(errors, nameof(TestCommand), TestCommand);
        return errors;
    }
}
