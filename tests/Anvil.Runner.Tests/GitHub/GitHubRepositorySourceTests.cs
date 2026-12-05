using System.Net;
using System.Text;
using Anvil.Runner.Docker;
using Anvil.Runner.GitHub;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Tests.GitHub;

public sealed class GitHubRepositorySourceTests
{
    private const string Token = "test-github-token";
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;
    private static readonly string FirstPage = GitHubRepositorySource.FirstPage.AbsoluteUri;

    private readonly FakeGitHub _gitHub = new();

    private GitHubRepositorySource Source(string? token = Token) =>
        new(new HttpClient(_gitHub), Options.Create(new SessionContainerOptions { GitHubToken = token }));

    [Fact]
    public async Task List_WithoutAToken_AsksGitHubNothing()
    {
        var list = await Source(token: null).ListAsync(Cancellation);

        Assert.False(list.HasToken);
        Assert.Empty(list.Repositories);
        Assert.Empty(_gitHub.Requests);
    }

    [Fact]
    public async Task List_ReturnsWhatTheTokenCanReadAndWhetherItCanPush()
    {
        _gitHub.Pages[FirstPage] = $"[{FakeGitHub.Repository("meg/api", isPrivate: true)},{FakeGitHub.Repository("meg/anvil")}]";
        _gitHub.Pushable.Add("meg/api");

        var list = await Source().ListAsync(Cancellation);

        Assert.True(list.HasToken);
        Assert.Equal(
            [
                new GitHubRepository("meg/api", "https://github.com/meg/api.git", "About meg/api", true, true, new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)),
                new GitHubRepository("meg/anvil", "https://github.com/meg/anvil.git", "About meg/anvil", false, false, new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)),
            ],
            list.Repositories);
    }

    [Fact]
    public async Task List_FollowsEveryPage()
    {
        const string second = "https://api.github.com/user/repos?per_page=100&sort=pushed&page=2";
        _gitHub.Pages[FirstPage] = $"[{FakeGitHub.Repository("meg/one")}]";
        _gitHub.NextPages[FirstPage] = second;
        _gitHub.Pages[second] = $"[{FakeGitHub.Repository("meg/two")}]";

        var list = await Source().ListAsync(Cancellation);

        Assert.Equal(["meg/one", "meg/two"], list.Repositories.Select(repository => repository.FullName));
    }

    [Fact]
    public async Task List_SendsTheTokenOnlyInHeaders()
    {
        _gitHub.Pages[FirstPage] = $"[{FakeGitHub.Repository("meg/api")}]";

        await Source().ListAsync(Cancellation);

        var requests = _gitHub.Requests.ToList();
        Assert.All(requests, request => Assert.DoesNotContain(Token, request.RequestUri?.AbsoluteUri, StringComparison.Ordinal));
        Assert.Equal(("Bearer", Token), (requests[0].Headers.Authorization?.Scheme, requests[0].Headers.Authorization?.Parameter));
        var basic = Encoding.UTF8.GetString(Convert.FromBase64String(requests[1].Headers.Authorization?.Parameter ?? ""));
        Assert.Equal($"x-access-token:{Token}", basic);
        Assert.Equal("https://github.com/meg/api.git/info/refs?service=git-receive-pack", requests[1].RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task List_SkipsRepositoriesWithoutAPlainHttpsCloneUrl()
    {
        _gitHub.Pages[FirstPage] = """[{"full_name":"meg/odd","clone_url":"git@github.com:meg/odd.git","private":false}]""";

        Assert.Empty((await Source().ListAsync(Cancellation)).Repositories);
    }

    [Fact]
    public async Task List_SaysWhenGitHubRefusesTheToken()
    {
        _gitHub.ListingStatus = HttpStatusCode.Unauthorized;

        var failure = await Assert.ThrowsAsync<GitHubUnavailableException>(() => Source().ListAsync(Cancellation));

        Assert.Contains("401", failure.Message, StringComparison.Ordinal);
    }
}
