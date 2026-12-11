namespace Anvil.Api.Repositories;

public sealed record RepositoryDefinition(
    string Name,
    string CloneUrl,
    Toolchain Toolchain = Toolchain.None,
    string? BuildCommand = null,
    string? TestCommand = null)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidName(Name))
        {
            errors[nameof(Name)] = [NameError];
        }

        if (!IsHttpsUrlWithoutCredentials(CloneUrl))
        {
            errors[nameof(CloneUrl)] = ["Clone URL must be an https URL without credentials."];
        }

        AddCommandErrors(errors, nameof(BuildCommand), BuildCommand);
        AddCommandErrors(errors, nameof(TestCommand), TestCommand);
        return errors;
    }

    // Empty means no command. The runner takes a command on one line.
    internal static void AddCommandErrors(Dictionary<string, string[]> errors, string field, string? command)
    {
        if (command is not null && (command.Trim().Length > Repository.CommandMaxLength || command.Trim().Any(char.IsControl)))
        {
            errors[field] = [$"A command is one line of at most {Repository.CommandMaxLength} characters."];
        }
    }

    internal static string NameError => $"Name is required and at most {Repository.NameMaxLength} characters.";

    internal static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= Repository.NameMaxLength;

    private static bool IsHttpsUrlWithoutCredentials(string? cloneUrl) =>
        cloneUrl is { Length: <= Repository.CloneUrlMaxLength }
        && Uri.TryCreate(cloneUrl.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(uri.UserInfo);
}
