using Anvil.Runner.GitHub;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Api;

internal sealed class FakeGitHubRepositorySource : IGitHubRepositorySource
{
    public GitHubRepositoryList List { get; set; } = GitHubRepositoryList.WithoutToken;

    public Exception? Failure { get; set; }

    public Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken) =>
        Failure is { } failure ? Task.FromException<GitHubRepositoryList>(failure) : Task.FromResult(List);

    public GitHubPullRequest? PullRequest { get; set; }

    public (RepositoryUrl Repository, string Branch)? AskedFor { get; private set; }

    public Task<GitHubPullRequest?> FindPullRequestAsync(RepositoryUrl repository, string branch, CancellationToken cancellationToken)
    {
        AskedFor = (repository, branch);
        return Failure is { } failure ? Task.FromException<GitHubPullRequest?>(failure) : Task.FromResult(PullRequest);
    }

    public GitHubContributions Contributions { get; set; } = GitHubContributions.WithoutToken;

    public Task<GitHubContributions> ContributionsAsync(CancellationToken cancellationToken) =>
        Failure is { } failure ? Task.FromException<GitHubContributions>(failure) : Task.FromResult(Contributions);
}
