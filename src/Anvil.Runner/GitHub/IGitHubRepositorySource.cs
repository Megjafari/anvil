using Anvil.Runner.Sessions;

namespace Anvil.Runner.GitHub;

public interface IGitHubRepositorySource
{
    Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken);

    // The newest pull request from the branch, open or not. Null when there is none or the repository is not on GitHub.
    Task<GitHubPullRequest?> FindPullRequestAsync(RepositoryUrl repository, string branch, CancellationToken cancellationToken);

    Task<GitHubContributions> ContributionsAsync(CancellationToken cancellationToken);
}
