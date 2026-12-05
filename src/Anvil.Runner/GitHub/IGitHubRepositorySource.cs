namespace Anvil.Runner.GitHub;

public interface IGitHubRepositorySource
{
    Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken);
}
