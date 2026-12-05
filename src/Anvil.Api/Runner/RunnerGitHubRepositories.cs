namespace Anvil.Api.Runner;

public sealed record RunnerGitHubRepository(
    string FullName,
    string CloneUrl,
    string? Description,
    bool IsPrivate,
    bool CanPush,
    DateTimeOffset? PushedAt);

public sealed record RunnerGitHubRepositoryList(bool HasToken, IReadOnlyList<RunnerGitHubRepository> Repositories);
