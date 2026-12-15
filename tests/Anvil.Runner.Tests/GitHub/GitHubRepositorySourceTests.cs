using System.Net;
using System.Text;
using Anvil.Runner.Credentials;
using Anvil.Runner.Docker;
using Anvil.Runner.GitHub;
using Anvil.Runner.Sessions;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Tests.GitHub;

public sealed class GitHubRepositorySourceTests
{
    private const string Token = "test-github-token";
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;
    private static readonly string FirstPage = GitHubRepositorySource.FirstPage.AbsoluteUri;

    private readonly FakeGitHub _gitHub = new();

    private GitHubRepositorySource Source(string? token = Token) =>
        new(new HttpClient(_gitHub), new OptionsCredentialStore(Options.Create(new SessionContainerOptions { GitHubToken = token })));

    [Fact]
    public async Task Contributions_ReadsTheCalendarWithGitHubsLevels()
    {
        _gitHub.Pages[GitHubRepositorySource.GraphQl.AbsoluteUri] = """
            {"data":{"viewer":{"contributionsCollection":{"contributionCalendar":{"totalContributions":7,"weeks":[
              {"contributionDays":[{"date":"2026-12-13","contributionCount":0,"contributionLevel":"NONE"},
                                   {"date":"2026-12-14","contributionCount":5,"contributionLevel":"THIRD_QUARTILE"}]},
              {"contributionDays":[{"date":"2026-12-15","contributionCount":2,"contributionLevel":"FIRST_QUARTILE"}]}]}}}}}
            """;

        var contributions = await Source().ContributionsAsync(Cancellation);

        Assert.True(contributions.HasToken);
        Assert.Equal(7, contributions.Total);
        Assert.Equal(
            [new ContributionDay(new DateOnly(2026, 12, 13), 0, 0), new ContributionDay(new DateOnly(2026, 12, 14), 5, 3), new ContributionDay(new DateOnly(2026, 12, 15), 2, 1)],
            contributions.Days);
        var request = Assert.Single(_gitHub.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(Token, request.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task Contributions_WithoutAToken_AsksGitHubNothing()
    {
        var contributions = await Source(token: null).ContributionsAsync(Cancellation);

        Assert.False(contributions.HasToken);
        Assert.Empty(_gitHub.Requests);
    }

    [Fact]
    public async Task Contributions_SaysWhenGitHubRefuses()
    {
        _gitHub.ListingStatus = HttpStatusCode.Unauthorized;

        var failure = await Assert.ThrowsAsync<GitHubUnavailableException>(() => Source().ContributionsAsync(Cancellation));

        Assert.Contains("401", failure.Message, StringComparison.Ordinal);
    }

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

    private const string PullsPage = "https://api.github.com/repos/meg/anvil/pulls?state=all&per_page=1&head=meg:anvil%2Fabc";
    private const string ChecksPage = "https://api.github.com/repos/meg/anvil/commits/f00d/check-runs?per_page=100";

    private const string WorkflowRunsPage = "https://api.github.com/repos/meg/anvil/actions/runs?head_sha=f00d&per_page=100";

    private static RepositoryUrl Url(string text) =>
        RepositoryUrl.TryParse(text, out var url) ? url : throw new ArgumentException("Not a repository URL.", nameof(text));

    private static string Pull(string state = "open", string mergedAt = "null") =>
        $$$"""[{"number":7,"html_url":"https://github.com/meg/anvil/pull/7","title":"Fix it","state":"{{{state}}}","merged_at":{{{mergedAt}}},"head":{"sha":"f00d"}}]""";

    [Fact]
    public async Task FindPullRequest_ReturnsTheNewestOneFromTheBranchWithItsChecks()
    {
        _gitHub.Pages[PullsPage] = Pull();
        _gitHub.Pages[ChecksPage] = """{"check_runs":[{"status":"completed","conclusion":"success"},{"status":"in_progress","conclusion":null}]}""";

        var pullRequest = await Source().FindPullRequestAsync(Url("https://github.com/meg/anvil.git"), "anvil/abc", Cancellation);

        Assert.Equal(new GitHubPullRequest(7, "https://github.com/meg/anvil/pull/7", "Fix it", PullRequestState.Open, ChecksState.Pending), pullRequest);
        Assert.All(_gitHub.Requests, request => Assert.Equal("Bearer", request.Headers.Authorization?.Scheme));
    }

    [Fact]
    public async Task FindPullRequest_ReadsActionsWhenTheTokenMayNotReadCheckRuns()
    {
        _gitHub.Pages[PullsPage] = Pull();
        _gitHub.Refused[ChecksPage] = HttpStatusCode.Forbidden;
        _gitHub.Pages[WorkflowRunsPage] = """{"workflow_runs":[{"status":"completed","conclusion":"success"},{"status":"completed","conclusion":"failure"}]}""";

        var pullRequest = await Source().FindPullRequestAsync(Url("https://github.com/meg/anvil.git"), "anvil/abc", Cancellation);

        Assert.Equal(ChecksState.Failing, pullRequest?.Checks);
    }

    [Fact]
    public async Task FindPullRequest_ChecksAreUnknownWhenGitHubAnswersNeither()
    {
        _gitHub.Pages[PullsPage] = Pull();
        _gitHub.Refused[ChecksPage] = HttpStatusCode.Forbidden;
        _gitHub.Refused[WorkflowRunsPage] = HttpStatusCode.Forbidden;

        var pullRequest = await Source().FindPullRequestAsync(Url("https://github.com/meg/anvil.git"), "anvil/abc", Cancellation);

        Assert.Equal(ChecksState.Unknown, pullRequest?.Checks);
    }

    [Fact]
    public async Task FindPullRequest_TellsMergedFromClosed()
    {
        _gitHub.Pages[PullsPage] = Pull("closed", "\"2026-12-12T10:00:00Z\"");
        _gitHub.Pages[ChecksPage] = """{"check_runs":[]}""";

        var pullRequest = await Source().FindPullRequestAsync(Url("https://github.com/meg/anvil"), "anvil/abc", Cancellation);

        Assert.Equal(PullRequestState.Merged, pullRequest?.State);
    }

    [Fact]
    public async Task FindPullRequest_IsNullWithoutOneOrOffGitHub()
    {
        var none = await Source().FindPullRequestAsync(Url("https://github.com/meg/anvil.git"), "anvil/abc", Cancellation);
        var elsewhere = await Source().FindPullRequestAsync(Url("https://gitlab.com/meg/anvil.git"), "anvil/abc", Cancellation);
        var dots = await Source().FindPullRequestAsync(Url("https://github.com/meg/...git"), "anvil/abc", Cancellation);

        Assert.Null(none);
        Assert.Null(elsewhere);
        Assert.Null(dots);
        Assert.Single(_gitHub.Requests);
    }

    [Fact]
    public async Task FindPullRequest_SaysWhenGitHubRefuses()
    {
        _gitHub.ListingStatus = HttpStatusCode.Forbidden;

        await Assert.ThrowsAsync<GitHubUnavailableException>(() =>
            Source().FindPullRequestAsync(Url("https://github.com/meg/anvil.git"), "anvil/abc", Cancellation));
    }

    [Theory]
    [InlineData(ChecksState.None)]
    [InlineData(ChecksState.Passing, "completed:success", "completed:skipped", "completed:neutral")]
    [InlineData(ChecksState.Pending, "completed:success", "queued:")]
    [InlineData(ChecksState.Failing, "in_progress:", "completed:failure")]
    [InlineData(ChecksState.Failing, "completed:timed_out")]
    public void SummarizeChecks_FailsOnAnyFailureThenWaitsForTheRest(ChecksState expected, params string[] runs)
    {
        var parsed = runs.Select(run => run.Split(':')).Select(parts => (parts[0], parts[1].Length == 0 ? null : parts[1]));

        Assert.Equal(expected, GitHubRepositorySource.SummarizeChecks(parsed));
    }
}
