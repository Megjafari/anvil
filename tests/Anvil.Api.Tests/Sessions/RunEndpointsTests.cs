using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Sessions;

public sealed class RunEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Start_RunsTheRepositorysCommandAndNothingElse()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var changed = await _api.Http.PatchAsJsonAsync($"/api/repositories/{repository.Id}", new { testCommand = "  dotnet test  " }, Cancellation);
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/runs";

        var test = await _api.Http.PostAsJsonAsync(path, new { kind = "Test", command = "rm -rf /" }, Cancellation);
        var started = await ApiClient.ReadAsync<RunnerStartedRun>(test);
        var build = await _api.Http.PostAsJsonAsync(path, new { kind = "Build" }, Cancellation);
        var runs = await _api.Http.GetFromJsonAsync<List<RunnerRun>>(path, Cancellation);
        var output = await _api.Http.GetFromJsonAsync<RunnerRunOutput>($"{path}/{started.Id}", Cancellation);
        var stopped = await _api.Http.PostAsync($"{path}/{started.Id}/stop", null, Cancellation);

        Assert.Equal("dotnet test", (await ApiClient.ReadAsync<RepositoryResponse>(changed)).TestCommand);
        Assert.Equal("dotnet test", Assert.Single(runs ?? []).Command);
        Assert.Equal(HttpStatusCode.BadRequest, build.StatusCode);
        Assert.Equal("output", output?.Output);
        Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        Assert.Contains(Guid.Parse(started.Id!), factory.Runner.StoppedRuns);
    }

    [Fact]
    public async Task Start_IsRefusedWhileAnotherRunIsGoingOrTheSessionIsStopped()
    {
        var repository = await _api.RegisterRepositoryAsync();
        await _api.Http.PatchAsJsonAsync($"/api/repositories/{repository.Id}", new { buildCommand = "npm run build" }, Cancellation);
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/runs";

        factory.Runner.RunIsGoing = true;
        var busy = await _api.Http.PostAsJsonAsync(path, new { kind = "Build" }, Cancellation);
        factory.Runner.RunIsGoing = false;
        await _api.PostSessionAsync(session.Id, "stop");
        var notRunning = await _api.Http.PostAsJsonAsync(path, new { kind = "Build" }, Cancellation);
        var unknown = await _api.Http.PostAsJsonAsync($"/api/sessions/{Guid.NewGuid()}/runs", new { kind = "Build" }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, notRunning.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Commands_CanBeClearedAndMustFitOnOneLine()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var path = $"/api/repositories/{repository.Id}";
        await _api.Http.PatchAsJsonAsync(path, new { buildCommand = "make", testCommand = "make test" }, Cancellation);

        var cleared = await _api.Http.PatchAsJsonAsync(path, new { buildCommand = "" }, Cancellation);
        var twoLines = await _api.Http.PatchAsJsonAsync(path, new { testCommand = "a\nb" }, Cancellation);

        var current = await ApiClient.ReadAsync<RepositoryResponse>(cleared);
        Assert.Equal((null, "make test"), (current.BuildCommand, current.TestCommand));
        Assert.Equal(HttpStatusCode.BadRequest, twoLines.StatusCode);
    }
}
