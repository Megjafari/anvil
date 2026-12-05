namespace Anvil.Api.Repositories;

public sealed record GitHubRepositoryResponse(
    string FullName,
    string Name,
    string CloneUrl,
    string? Description,
    bool IsPrivate,
    bool CanPush,
    DateTimeOffset? PushedAt,
    Guid? RepositoryId);

public sealed record GitHubRepositoriesResponse(bool HasToken, IReadOnlyList<GitHubRepositoryResponse> Repositories);
