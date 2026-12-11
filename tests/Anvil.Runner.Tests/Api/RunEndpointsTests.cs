using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.Sessions;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Runner.Tests.Api;

public sealed class RunEndpointsTests : IDisposable
{
    private const string RunId = "019b0c5d7c3a7f1e8f0a1b2c3d4e5f60";
    private const string RunLine = $"{RunId}\tFinished\t1\t1765400000000\t1765400002500\tTest\tdotnet test\n";

    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private readonly RunnerApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Start_NeedsARunningSessionAndAOneLineCommand()
    {
        var (client, id) = await RunningSessionAsync();
        var path = $"/sessions/{id}/runs";

        var started = await client.PostAsJsonAsync(path, new StartRunRequest("Test", "dotnet test"), Cancellation);
        var twoLines = await client.PostAsJsonAsync(path, new StartRunRequest("Test", "a\nb"), Cancellation);
        var empty = await client.PostAsJsonAsync(path, new StartRunRequest("Test", " "), Cancellation);
        var notRunning = await client.PostAsJsonAsync($"/sessions/{Guid.NewGuid():N}/runs", new StartRunRequest("Test", "a"), Cancellation);
        Runtime.CommandOutput = _ => "busy\n";
        var busy = await client.PostAsJsonAsync(path, new StartRunRequest("Test", "dotnet test"), Cancellation);

        Assert.True(Guid.TryParseExact((await started.Content.ReadFromJsonAsync<StartedRunResponse>(Cancellation))?.Id, "N", out _));
        Assert.Equal(HttpStatusCode.BadRequest, twoLines.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notRunning.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
    }

    [Fact]
    public async Task ListAndRead_ShowTheResultAndOutput()
    {
        var (client, id) = await RunningSessionAsync();
        Runtime.CommandOutput = command => command.Count > 3 ? $"{RunLine}12\nFailed!\nDone." : RunLine;

        var runs = await client.GetFromJsonAsync<List<SessionRun>>($"/sessions/{id}/runs", Cancellation);
        var read = await client.GetFromJsonAsync<RunOutput>($"/sessions/{id}/runs/{RunId}", Cancellation);
        Runtime.CommandOutput = _ => "missing\n";
        var missing = await client.GetAsync($"/sessions/{id}/runs/{RunId}", Cancellation);
        var badId = await client.GetAsync($"/sessions/{id}/runs/..%2F..", Cancellation);

        var run = Assert.Single(runs ?? []);
        Assert.Equal(("Test", "dotnet test", RunState.Finished, 1), (run.Name, run.Command, run.State, run.ExitCode));
        Assert.Equal(TimeSpan.FromSeconds(2.5), run.FinishedAt - run.StartedAt);
        Assert.Equal(run, read?.Run);
        Assert.Equal("Failed!\nDone.", read?.Output);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, badId.StatusCode);
    }

    private InMemorySessionRuntime Runtime => (InMemorySessionRuntime)_factory.Services.GetRequiredService<ISessionRuntime>();

    private async Task<(HttpClient Client, string Id)> RunningSessionAsync()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Anvil-Runner-Key", RunnerApiFactory.ApiKey);
        var id = Guid.NewGuid().ToString("N");
        await client.PutAsJsonAsync($"/sessions/{id}", new StartSessionRequest("https://github.com/example/anvil.git"), Cancellation);
        return (client, id);
    }
}
