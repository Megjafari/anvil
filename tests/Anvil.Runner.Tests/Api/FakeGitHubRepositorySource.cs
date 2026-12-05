using Anvil.Runner.GitHub;

namespace Anvil.Runner.Tests.Api;

internal sealed class FakeGitHubRepositorySource : IGitHubRepositorySource
{
    public GitHubRepositoryList List { get; set; } = GitHubRepositoryList.WithoutToken;

    public Exception? Failure { get; set; }

    public Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken) =>
        Failure is { } failure ? Task.FromException<GitHubRepositoryList>(failure) : Task.FromResult(List);
}
