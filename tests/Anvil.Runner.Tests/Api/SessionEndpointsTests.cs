using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Mvc;

namespace Anvil.Runner.Tests.Api;

public sealed class SessionEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private static readonly StartSessionRequest Repository = new("https://github.com/example/anvil.git");

    private HttpClient AuthorizedClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        return client;
    }

    [Fact]
    public async Task Sessions_RejectRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sessions_RejectRequestsWithWrongApiKey()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, "wrong-key");

        var response = await client.GetAsync("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Healthz_IsAvailableWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/healthz", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StartSession_ReturnsRunningSessionThatShowsUpInList()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");

        var started = await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);
        var session = await started.Content.ReadFromJsonAsync<SessionResponse>(Cancellation);
        var sessions = await client.GetFromJsonAsync<List<SessionResponse>>("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(id, session?.Id);
        Assert.Equal("Running", session?.State);
        Assert.Contains(sessions ?? [], listed => listed.Id == id);
    }

    [Fact]
    public async Task StopSession_RemovesItAndReturnsNotFoundAfterwards()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var stopped = await client.PostAsync($"/sessions/{id}/stop", content: null, Cancellation);
        var stoppedAgain = await client.PostAsync($"/sessions/{id}/stop", content: null, Cancellation);
        var lookup = await client.GetAsync($"/sessions/{id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, stoppedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Fact]
    public async Task Diff_IsThereOnlyForARunningSession()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        var missing = await client.GetAsync($"/sessions/{id}/diff", Cancellation);
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var diff = await client.GetFromJsonAsync<SessionDiff>($"/sessions/{id}/diff", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.StartsWith("diff --git", diff?.Patch, StringComparison.Ordinal);
        Assert.Equal(["a"], diff?.StagedPaths);
        Assert.Equal([new SessionCommit("abc1234", "Fix it")], diff?.Commits);
    }

    [Fact]
    public async Task Files_NeedAnActionAndPathsInsideTheRepository()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        var notRunning = await client.PostAsJsonAsync($"/sessions/{id}/files", new { action = "Stage", paths = new[] { "a" } }, Cancellation);
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var staged = await client.PostAsJsonAsync($"/sessions/{id}/files", new { action = "Stage", paths = new[] { "src/a b.txt" } }, Cancellation);
        var noAction = await client.PostAsJsonAsync($"/sessions/{id}/files", new { paths = new[] { "a" } }, Cancellation);
        var noPaths = await client.PostAsJsonAsync($"/sessions/{id}/files", new { action = "Discard", paths = Array.Empty<string>() }, Cancellation);
        var outside = await client.PostAsJsonAsync($"/sessions/{id}/files", new { action = "Discard", paths = new[] { "src/../../etc" } }, Cancellation);
        var absolute = await client.PostAsJsonAsync($"/sessions/{id}/files", new { action = "Discard", paths = new[] { "/etc/passwd" } }, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, notRunning.StatusCode);
        Assert.True((await staged.Content.ReadFromJsonAsync<GitResult>(Cancellation))?.Succeeded);
        Assert.Equal(HttpStatusCode.BadRequest, noAction.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noPaths.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, absolute.StatusCode);
    }

    [Fact]
    public async Task CommitAndPush_NeedARunningSessionAndCommitNeedsAMessage()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        var notRunning = await client.PostAsync($"/sessions/{id}/push", null, Cancellation);
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var withoutMessage = await client.PostAsJsonAsync($"/sessions/{id}/commit", new CommitRequest(" "), Cancellation);
        var committed = await client.PostAsJsonAsync($"/sessions/{id}/commit", new CommitRequest("Fix it"), Cancellation);
        var pushed = await client.PostAsync($"/sessions/{id}/push", null, Cancellation);
        var result = await pushed.Content.ReadFromJsonAsync<PushResult>(Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, notRunning.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutMessage.StatusCode);
        Assert.True((await committed.Content.ReadFromJsonAsync<GitResult>(Cancellation))?.Succeeded);
        Assert.True(result?.Succeeded);
        Assert.Equal($"anvil/{id}", result?.Branch);
    }

    [Fact]
    public async Task Input_NeedsTextAndARunningSession()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        var notRunning = await client.PostAsJsonAsync($"/sessions/{id}/input", new InputRequest("yes"), Cancellation);
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var withoutText = await client.PostAsJsonAsync($"/sessions/{id}/input", new InputRequest(" "), Cancellation);
        var sent = await client.PostAsJsonAsync($"/sessions/{id}/input", new InputRequest("yes"), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, notRunning.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutText.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
    }

    [Fact]
    public async Task StartSession_UsesTheToolchainsImageAndRefusesOneThatIsNotConfigured()
    {
        var client = AuthorizedClient();
        var plain = Guid.NewGuid();
        var dotNet = Guid.NewGuid();
        var node = Guid.NewGuid();

        await client.PutAsJsonAsync($"/sessions/{plain:N}", Repository, Cancellation);
        await client.PutAsJsonAsync($"/sessions/{dotNet:N}", Repository with { Toolchain = Toolchain.DotNet }, Cancellation);
        var refused = await client.PutAsJsonAsync($"/sessions/{node:N}", new { cloneUrl = Repository.CloneUrl, toolchain = "Node" }, Cancellation);

        Assert.Equal("anvil-agent:test", ((InMemorySessionRuntime)factory.Services.GetRequiredService<ISessionRuntime>()).Images[SessionId.From(plain)]);
        Assert.Equal("anvil-agent-dotnet:test", ((InMemorySessionRuntime)factory.Services.GetRequiredService<ISessionRuntime>()).Images[SessionId.From(dotNet)]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Contains("no image for the Node toolchain", await refused.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://github.com/example/anvil.git")]
    [InlineData("https://user:token@github.com/example/anvil.git")]
    [InlineData("not a url")]
    [InlineData(null)]
    public async Task StartSession_RejectsCloneUrlsThatAreNotPlainHttps(string? cloneUrl)
    {
        var response = await AuthorizedClient().PutAsJsonAsync(
            $"/sessions/{Guid.NewGuid():N}",
            new StartSessionRequest(cloneUrl),
            Cancellation);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("CloneUrl", problem?.Errors.Keys ?? []);
    }

    [Fact]
    public async Task StartSession_WritesTheRunCommandsToTheSession()
    {
        using var runner = new RunnerApiFactory();
        var commands = new List<IList<string>>();
        ((InMemorySessionRuntime)runner.Services.GetRequiredService<ISessionRuntime>()).CommandOutput = command =>
        {
            commands.Add(command);
            return "ok\n";
        };
        var client = runner.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);

        var response = await client.PutAsJsonAsync(
            $"/sessions/{Guid.NewGuid():N}",
            new StartSessionRequest("https://github.com/example/anvil.git", BuildCommand: "make", TestCommand: null),
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["make", ""], commands.Single().TakeLast(2));
    }

    [Fact]
    public async Task StartSession_RejectsACommandOnMoreThanOneLine()
    {
        var response = await AuthorizedClient().PutAsJsonAsync(
            $"/sessions/{Guid.NewGuid():N}",
            new StartSessionRequest("https://github.com/example/anvil.git", TestCommand: "make\nrm -rf /"),
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task StartSession_ReportsAFailedCheckoutAsUnprocessable()
    {
        var response = await AuthorizedClient().PutAsJsonAsync(
            $"/sessions/{Guid.NewGuid():N}",
            new StartSessionRequest(InMemorySessionRuntime.UnreachableRepository),
            Cancellation);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal($"Could not fetch {InMemorySessionRuntime.UnreachableRepository}.", problem?.Detail);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000000000000000000000000000")]
    public async Task Sessions_RejectInvalidIds(string id)
    {
        var response = await AuthorizedClient().GetAsync($"/sessions/{id}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Start_PassesTheLimitsOnAndRefusesTooSmallOnes()
    {
        var client = AuthorizedClient();
        var limits = new SessionLimits(Cpus: 2, MemoryBytes: 4L * 1024 * 1024 * 1024);

        var started = await client.PutAsJsonAsync($"/sessions/{Guid.NewGuid():N}", Repository with { Limits = limits }, Cancellation);
        var refused = await client.PutAsJsonAsync($"/sessions/{Guid.NewGuid():N}", Repository with { Limits = new SessionLimits(Cpus: 0.1) }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(limits, ((InMemorySessionRuntime)factory.Services.GetRequiredService<ISessionRuntime>()).LastLimits);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }
}
