using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.GitHub;
using Microsoft.AspNetCore.Mvc;

namespace Anvil.Runner.Tests.Api;

public sealed class GitHubEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private HttpClient AuthorizedClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        return client;
    }

    [Fact]
    public async Task Repositories_RejectRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/github/repositories", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Contributions_ReturnsTheCalendar()
    {
        factory.GitHub.Contributions = new GitHubContributions(true, 3, [new ContributionDay(new DateOnly(2026, 12, 15), 3, 2)]);
        try
        {
            var contributions = await AuthorizedClient().GetFromJsonAsync<GitHubContributions>("/github/contributions", Cancellation);

            Assert.NotNull(contributions);
            Assert.Equal(3, contributions.Total);
            Assert.Equal(2, Assert.Single(contributions.Days).Level);
        }
        finally
        {
            factory.GitHub.Contributions = GitHubContributions.WithoutToken;
        }
    }

    [Fact]
    public async Task Repositories_ReturnsTheList()
    {
        factory.GitHub.List = new GitHubRepositoryList(true, [new GitHubRepository("meg/api", "https://github.com/meg/api.git", null, true, true, null)]);
        try
        {
            var list = await AuthorizedClient().GetFromJsonAsync<GitHubRepositoryList>("/github/repositories", Cancellation);

            Assert.NotNull(list);
            Assert.True(list.HasToken);
            Assert.Equal("meg/api", Assert.Single(list.Repositories).FullName);
        }
        finally
        {
            factory.GitHub.List = GitHubRepositoryList.WithoutToken;
        }
    }

    [Fact]
    public async Task Repositories_ExplainsWhenGitHubFails()
    {
        factory.GitHub.Failure = new GitHubUnavailableException("GitHub answered 401 when listing repositories.");
        try
        {
            var response = await AuthorizedClient().GetAsync("/github/repositories", Cancellation);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Equal("GitHub answered 401 when listing repositories.", problem?.Detail);
        }
        finally
        {
            factory.GitHub.Failure = null;
        }
    }

    [Fact]
    public async Task PullRequest_LooksUpTheSessionsOwnBranch()
    {
        var id = Guid.CreateVersion7();
        factory.GitHub.PullRequest = new GitHubPullRequest(7, "https://github.com/meg/anvil/pull/7", "Fix it", PullRequestState.Open, ChecksState.Passing);
        try
        {
            var client = AuthorizedClient();
            var found = await client.GetFromJsonAsync<GitHubPullRequest>($"/github/pull-requests/{id:N}?repository=https://github.com/meg/anvil.git", Cancellation);
            var invalid = await client.GetAsync($"/github/pull-requests/{id:N}?repository=ssh://github.com/meg/anvil", Cancellation);
            factory.GitHub.PullRequest = null;
            var none = await client.GetAsync($"/github/pull-requests/{id:N}?repository=https://github.com/meg/anvil.git", Cancellation);

            Assert.Equal(ChecksState.Passing, found?.Checks);
            Assert.Equal($"anvil/{id:N}", factory.GitHub.AskedFor?.Branch);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        }
        finally
        {
            factory.GitHub.PullRequest = null;
        }
    }

}
