using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Sessions;

public sealed class SessionEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Start_AnswersAtOnceAndRunsSessionInTheBackground()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.StartGate = new TaskCompletionSource();
        SessionResponse requested;
        try
        {
            requested = await _api.RequestSessionAsync(repository.Id);
        }
        finally
        {
            factory.Runner.StartGate.SetResult();
            factory.Runner.StartGate = null;
        }

        var started = await _api.WaitUntilStartedAsync(requested.Id);

        Assert.Equal(SessionState.Starting, requested.State);
        Assert.Equal(SessionState.Running, started.State);
        Assert.Equal(repository.Id, started.RepositoryId);
        Assert.Contains(("start", started.Id), factory.Runner.Calls);
        Assert.Equal(repository.CloneUrl, factory.Runner.CloneUrls[started.Id]);
    }

    [Fact]
    public async Task Start_RejectsUnknownRepository()
    {
        var response = await _api.Http.PostAsJsonAsync("/api/sessions", new StartSessionRequest(Guid.NewGuid()), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Diff_ComesFromTheRunnerWhileTheSessionRuns()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/diff";

        var diff = await _api.Http.GetFromJsonAsync<RunnerDiff>(path, Cancellation);
        factory.Runner.FailDiffs = true;
        var failed = await _api.Http.GetAsync(path, Cancellation);
        factory.Runner.FailDiffs = false;
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.GetAsync(path, Cancellation);
        var missing = await _api.Http.GetAsync($"/api/sessions/{Guid.NewGuid()}/diff", Cancellation);

        Assert.Equal("diff --git a/a b/a\n", diff?.Patch);
        Assert.True(diff?.IsTruncated);
        Assert.Equal(["a"], diff?.StagedPaths);
        Assert.Equal([new RunnerCommit("abc1234", "Fix it")], diff?.Commits);
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Files_AreChangedThroughTheRunnerOnlyForPathsInsideTheRepository()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/files";

        var staged = await _api.Http.PostAsJsonAsync(path, new { action = "Stage", paths = new[] { "src/a b.txt" } }, Cancellation);
        var outside = await _api.Http.PostAsJsonAsync(path, new { action = "Discard", paths = new[] { "../secret" } }, Cancellation);
        var noAction = await _api.Http.PostAsJsonAsync(path, new { paths = new[] { "a" } }, Cancellation);
        factory.Runner.GitFailure = "pathspec did not match";
        var failed = await _api.Http.PostAsJsonAsync(path, new { action = "Discard", paths = new[] { "gone" } }, Cancellation);
        factory.Runner.GitFailure = null;
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.PostAsJsonAsync(path, new { action = "Unstage", paths = new[] { "a" } }, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, staged.StatusCode);
        Assert.Contains(factory.Runner.FileChanges, change => change.Action == FileAction.Stage && change.Paths.SequenceEqual(["src/a b.txt"]));
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noAction.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
        Assert.Contains("pathspec did not match", await failed.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
    }

    [Fact]
    public async Task PullRequest_IsLookedUpForTheSessionEvenWhenStopped()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/pull-request";

        var none = await _api.Http.GetFromJsonAsync<PullRequestResponse>(path, Cancellation);
        var pullRequest = new RunnerPullRequest(7, "https://github.com/Megjafari/anvil/pull/7", "Fix it", "Open", "Passing");
        factory.Runner.PullRequests[session.Id] = pullRequest;
        await _api.PostSessionAsync(session.Id, "stop");
        var found = await _api.Http.GetFromJsonAsync<PullRequestResponse>(path, Cancellation);
        factory.Runner.FailPullRequests = true;
        var failed = await _api.Http.GetAsync(path, Cancellation);
        factory.Runner.FailPullRequests = false;
        var unknown = await _api.Http.GetAsync($"/api/sessions/{Guid.CreateVersion7()}/pull-request", Cancellation);

        Assert.Null(none?.PullRequest);
        Assert.Equal(pullRequest, found?.PullRequest);
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task CommitAndPush_GoThroughTheRunnerAndLinkToAPullRequest()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var commit = $"/api/sessions/{session.Id}/commit";
        var push = $"/api/sessions/{session.Id}/push";

        var withoutMessage = await _api.Http.PostAsJsonAsync(commit, new CommitRequest(""), Cancellation);
        var committed = await _api.Http.PostAsJsonAsync(commit, new CommitRequest("  Fix the login  "), Cancellation);
        var pushed = await _api.Http.PostAsync(push, null, Cancellation);
        var response = await pushed.Content.ReadFromJsonAsync<PushResponse>(Cancellation);
        factory.Runner.GitFailure = "rejected: non-fast-forward";
        var failed = await _api.Http.PostAsync(push, null, Cancellation);
        factory.Runner.GitFailure = null;
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.PostAsync(push, null, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, withoutMessage.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, committed.StatusCode);
        Assert.Contains("Fix the login", factory.Runner.CommitMessages);
        Assert.Equal(
            $"https://github.com/Megjafari/anvil/compare/anvil/{session.Id:N}?expand=1",
            response?.PullRequestUrl);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
        Assert.Contains("non-fast-forward", await failed.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
    }

    [Fact]
    public async Task Stop_ThenStart_RestartsTheSameSession()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);

        var stopped = await _api.PostSessionAsync(session.Id, "stop");
        var restarting = await _api.PostSessionAsync(session.Id, "start");
        var restarted = await _api.WaitUntilStartedAsync(session.Id);

        Assert.Equal(SessionState.Stopped, stopped.State);
        Assert.NotNull(stopped.EndedAt);
        Assert.Equal(SessionState.Starting, restarting.State);
        Assert.Null(restarting.EndedAt);
        Assert.Equal(SessionState.Running, restarted.State);
        Assert.Equal(session.Id, restarted.Id);
        Assert.Contains(("stop", session.Id), factory.Runner.Calls);
        Assert.Equal(2, factory.Runner.Calls.Count(call => call == ("start", session.Id)));
    }

    [Fact]
    public async Task Delete_RemovesSessionFromRunnerAndDatabase()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);

        var deleted = await _api.Http.DeleteAsync($"/api/sessions/{session.Id}", Cancellation);
        var lookup = await _api.Http.GetAsync($"/api/sessions/{session.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
        Assert.Contains(("delete", session.Id), factory.Runner.Calls);
    }

    [Fact]
    public async Task Start_MarksSessionFailedWhenRunnerIsUnavailable()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.FailStarts = true;
        try
        {
            var session = await _api.StartSessionAsync(repository.Id);

            Assert.Equal(SessionState.Failed, session.State);
            Assert.NotNull(session.FailureReason);
        }
        finally
        {
            factory.Runner.FailStarts = false;
        }
    }

    [Fact]
    public async Task Start_RecordsWhyTheCheckoutFailed()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.CheckoutFailure = "Could not fetch the repository.";
        try
        {
            var session = await _api.StartSessionAsync(repository.Id);

            Assert.Equal(SessionState.Failed, session.State);
            Assert.Equal("Could not fetch the repository.", session.FailureReason);
        }
        finally
        {
            factory.Runner.CheckoutFailure = null;
        }
    }

    [Fact]
    public async Task Stop_WhileStarting_KeepsTheSessionStopped()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var gate = factory.Runner.StartGate = new TaskCompletionSource();
        SessionResponse session;
        try
        {
            session = await _api.RequestSessionAsync(repository.Id);
            await WaitForRunnerCallAsync(("start", session.Id));
            await _api.PostSessionAsync(session.Id, "stop");
        }
        finally
        {
            gate.SetResult();
            factory.Runner.StartGate = null;
        }

        await WaitForRunnerCallCountAsync(("stop", session.Id), 2);

        Assert.Equal(SessionState.Stopped, (await _api.GetSessionAsync(session.Id)).State);
        Assert.False(factory.Runner.Containers.ContainsKey(session.Id));
    }

    [Fact]
    public async Task Delete_WhileStarting_RemovesTheContainerOnceItExists()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var gate = factory.Runner.StartGate = new TaskCompletionSource();
        SessionResponse session;
        try
        {
            session = await _api.RequestSessionAsync(repository.Id);
            await WaitForRunnerCallAsync(("start", session.Id));
            await _api.Http.DeleteAsync($"/api/sessions/{session.Id}", Cancellation);
        }
        finally
        {
            gate.SetResult();
            factory.Runner.StartGate = null;
        }

        await WaitForRunnerCallCountAsync(("delete", session.Id), 2);

        Assert.False(factory.Runner.Containers.ContainsKey(session.Id));
    }

    private Task WaitForRunnerCallAsync((string, Guid) call) => WaitForRunnerCallCountAsync(call, 1);

    private async Task WaitForRunnerCallCountAsync((string, Guid) call, int count)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (factory.Runner.Calls.Count(made => made == call) < count)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(25), timeout.Token);
        }
    }
}
