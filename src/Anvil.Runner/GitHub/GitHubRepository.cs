namespace Anvil.Runner.GitHub;

public sealed record GitHubRepository(
    string FullName,
    string CloneUrl,
    string? Description,
    bool IsPrivate,
    bool CanPush,
    DateTimeOffset? PushedAt);

public sealed record GitHubRepositoryList(bool HasToken, IReadOnlyList<GitHubRepository> Repositories)
{
    public static readonly GitHubRepositoryList WithoutToken = new(false, []);
}
