using Anvil.Api.Runner;

namespace Anvil.Api.Repositories;

public sealed class GitHubRepositoryCatalog(IRunnerClient runner, RepositoryService repositories)
{
    public async Task<GitHubRepositoriesResponse> ListAsync(CancellationToken cancellationToken)
    {
        var onGitHub = await runner.ListGitHubRepositoriesAsync(cancellationToken);
        var registered = (await repositories.ListAsync(cancellationToken))
            .GroupBy(repository => CloneKey(repository.CloneUrl))
            .ToDictionary(group => group.Key, group => group.First().Id);

        return new GitHubRepositoriesResponse(
            onGitHub.HasToken,
            [.. onGitHub.Repositories.Select(repository => new GitHubRepositoryResponse(
                repository.FullName,
                ShortName(repository.FullName),
                repository.CloneUrl,
                repository.Description,
                repository.IsPrivate,
                repository.CanPush,
                repository.PushedAt,
                registered.TryGetValue(CloneKey(repository.CloneUrl), out var id) ? id : null))]);
    }

    public static string CloneKey(string cloneUrl)
    {
        var key = cloneUrl.Trim().TrimEnd('/').ToLowerInvariant();
        return key.EndsWith(".git", StringComparison.Ordinal) ? key[..^4] : key;
    }

    private static string ShortName(string fullName) => fullName[(fullName.LastIndexOf('/') + 1)..];
}
