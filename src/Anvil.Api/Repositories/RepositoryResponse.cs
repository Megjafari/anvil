namespace Anvil.Api.Repositories;

public sealed record RepositoryResponse(Guid Id, string Name, string CloneUrl, DateTimeOffset CreatedAt)
{
    public static RepositoryResponse From(Repository repository) =>
        new(repository.Id, repository.Name, repository.CloneUrl, repository.CreatedAt);
}
