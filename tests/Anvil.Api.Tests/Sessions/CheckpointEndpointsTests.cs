using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Api.Tests.Sessions;

public sealed class CheckpointEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string CheckpointId = "1765400000000";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Checkpoints_AreListedSavedExplainedAndRestored()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        var path = $"/api/sessions/{session.Id}/checkpoints";

        var checkpoints = await _api.Http.GetFromJsonAsync<List<RunnerCheckpoint>>(path, Cancellation);
        var saved = await _api.Http.PostAsync(path, null, Cancellation);
        var changes = await _api.Http.GetFromJsonAsync<RunnerCheckpointChanges>($"{path}/{CheckpointId}/changes", Cancellation);
        var restored = await _api.Http.PostAsync($"{path}/{CheckpointId}/restore", null, Cancellation);
        var unknown = await _api.Http.PostAsync($"{path}/42/restore", null, Cancellation);

        Assert.Equal("Before: add dark mode", Assert.Single(checkpoints ?? []).Label);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("a.txt", Assert.Single(changes?.Files ?? []).Path);
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        Assert.Contains((session.Id, CheckpointId), factory.Runner.Restores);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Restore_IsRefusedWhileClaudeWorksOrTheSessionIsStopped()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        var path = $"/api/sessions/{session.Id}/checkpoints";
        factory.Runner.ReportActivity(session.Id, "Working");
        await SyncAsync();

        var working = await _api.Http.PostAsync($"{path}/{CheckpointId}/restore", null, Cancellation);
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, working.StatusCode);
        Assert.Contains("Claude is working", await working.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        Assert.DoesNotContain((session.Id, CheckpointId), factory.Runner.Restores);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
    }

    [Fact]
    public async Task Checkpoints_ExplainASessionFromAnOlderImage()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.CheckpointsOutdated = true;
        try
        {
            var response = await _api.Http.GetAsync($"/api/sessions/{session.Id}/checkpoints", Cancellation);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("Stop and start", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        }
        finally
        {
            factory.Runner.CheckpointsOutdated = false;
        }
    }

    private async Task SyncAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SessionStatusSync>().SyncAsync(Cancellation);
    }
}
