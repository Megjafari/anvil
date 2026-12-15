namespace Anvil.Api.Runner;

public sealed record RunnerGitHubRepository(
    string FullName,
    string CloneUrl,
    string? Description,
    bool IsPrivate,
    bool CanPush,
    DateTimeOffset? PushedAt);

public sealed record RunnerGitHubRepositoryList(bool HasToken, IReadOnlyList<RunnerGitHubRepository> Repositories);

public sealed record RunnerContributionDay(DateOnly Date, int Count, int Level);

public sealed record RunnerGitHubContributions(bool HasToken, int Total, IReadOnlyList<RunnerContributionDay> Days);
