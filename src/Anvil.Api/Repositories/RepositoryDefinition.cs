namespace Anvil.Api.Repositories;

public sealed record RepositoryDefinition(string Name, string CloneUrl)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length > Repository.NameMaxLength)
        {
            errors[nameof(Name)] = [$"Name is required and at most {Repository.NameMaxLength} characters."];
        }

        if (!IsHttpsUrlWithoutCredentials(CloneUrl))
        {
            errors[nameof(CloneUrl)] = ["Clone URL must be an https URL without credentials."];
        }

        return errors;
    }

    private static bool IsHttpsUrlWithoutCredentials(string? cloneUrl) =>
        cloneUrl is { Length: <= Repository.CloneUrlMaxLength }
        && Uri.TryCreate(cloneUrl.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(uri.UserInfo);
}
