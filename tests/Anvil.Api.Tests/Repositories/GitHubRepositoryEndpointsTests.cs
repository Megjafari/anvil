using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Anvil.Api.Tests.Repositories;

public sealed class GitHubRepositoryEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    private static RunnerGitHubRepository OnGitHub(string fullName, bool canPush = true) =>
        new(fullName, $"https://github.com/{fullName}.git", $"About {fullName}", IsPrivate: false, canPush, PushedAt: null);

    [Fact]
    public async Task GitHub_ListsRepositoriesAndMarksTheOnesAlreadyAdded()
    {
        var registered = await ApiClient.ReadAsync<RepositoryResponse>(await _api.Http.PostAsJsonAsync(
            "/api/repositories",
            new RepositoryDefinition("added-on-github", "https://github.com/Meg/Added-Repo"),
            Cancellation));
        factory.Runner.GitHubRepositories = new RunnerGitHubRepositoryList(
            true,
            [OnGitHub("meg/added-repo"), OnGitHub("meg/new-repo", canPush: false)]);

        var list = await _api.Http.GetFromJsonAsync<GitHubRepositoriesResponse>("/api/repositories/github", Cancellation);

        Assert.NotNull(list);
        Assert.True(list.HasToken);
        Assert.Equal(
            [
                new GitHubRepositoryResponse("meg/added-repo", "added-repo", "https://github.com/meg/added-repo.git", "About meg/added-repo", false, true, null, registered.Id),
                new GitHubRepositoryResponse("meg/new-repo", "new-repo", "https://github.com/meg/new-repo.git", "About meg/new-repo", false, false, null, null),
            ],
            list.Repositories);
    }

    [Fact]
    public async Task Contributions_PassesOnTheCalendar()
    {
        factory.Runner.GitHubContributions = new RunnerGitHubContributions(true, 5, [new RunnerContributionDay(new DateOnly(2026, 12, 15), 5, 3)]);
        try
        {
            var contributions = await _api.Http.GetFromJsonAsync<RunnerGitHubContributions>("/api/repositories/github/contributions", Cancellation);

            Assert.NotNull(contributions);
            Assert.Equal(5, contributions.Total);
            Assert.Equal(new RunnerContributionDay(new DateOnly(2026, 12, 15), 5, 3), Assert.Single(contributions.Days));
        }
        finally
        {
            factory.Runner.GitHubContributions = new RunnerGitHubContributions(false, 0, []);
        }
    }

    [Fact]
    public async Task GitHub_SaysWhenThereIsNoToken()
    {
        factory.Runner.GitHubRepositories = new RunnerGitHubRepositoryList(false, []);

        var list = await _api.Http.GetFromJsonAsync<GitHubRepositoriesResponse>("/api/repositories/github", Cancellation);

        Assert.False(list?.HasToken);
    }

    [Fact]
    public async Task GitHub_ExplainsWhyTheListIsMissing()
    {
        factory.Runner.GitHubFailure = "GitHub answered 401 when listing repositories.";
        try
        {
            var response = await _api.Http.GetAsync("/api/repositories/github", Cancellation);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Equal("GitHub answered 401 when listing repositories.", problem?.Detail);
        }
        finally
        {
            factory.Runner.GitHubFailure = null;
        }
    }

    [Theory]
    [InlineData("https://github.com/Meg/Anvil.git")]
    [InlineData("https://github.com/meg/anvil")]
    [InlineData("https://github.com/meg/anvil/")]
    public void CloneKey_IgnoresCaseAndTheGitSuffix(string cloneUrl)
    {
        Assert.Equal("https://github.com/meg/anvil", GitHubRepositoryCatalog.CloneKey(cloneUrl));
    }
}
