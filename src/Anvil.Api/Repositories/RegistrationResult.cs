namespace Anvil.Api.Repositories;

public sealed record RegistrationResult(Repository? Repository, Dictionary<string, string[]> Errors)
{
    public static RegistrationResult Registered(Repository repository) => new(repository, []);

    public static RegistrationResult Invalid(Dictionary<string, string[]> errors) => new(null, errors);
}
