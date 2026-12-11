using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Api.Tests.Sessions;

public sealed class SessionStatusSyncTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    private async Task<int> SyncAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SessionStatusSync>().SyncAsync(Cancellation);
    }

    private async Task<SessionResponse> GetSessionAsync(Guid id) =>
        await ApiClient.ReadAsync<SessionResponse>(await _api.Http.GetAsync($"/api/sessions/{id}", Cancellation));

    [Fact]
    public async Task Sync_StoresWhatTheSessionIsDoing()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.ReportActivity(session.Id, "WaitingForInput");

        await SyncAsync();
        var synced = await GetSessionAsync(session.Id);

        Assert.Equal(SessionState.Running, synced.State);
        Assert.Equal(SessionActivity.WaitingForInput, synced.Activity);
        Assert.NotNull(synced.ActivityChangedAt);
    }

    [Fact]
    public async Task Sync_StopsASessionWhoseContainerExited()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.ExitContainer(session.Id);

        await SyncAsync();
        var synced = await GetSessionAsync(session.Id);

        Assert.Equal(SessionState.Stopped, synced.State);
        Assert.NotNull(synced.EndedAt);
        Assert.Null(synced.Activity);
    }

    [Fact]
    public async Task Sync_StopsASessionWhoseContainerIsGone()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.Containers.TryRemove(session.Id, out _);

        await SyncAsync();

        Assert.Equal(SessionState.Stopped, (await GetSessionAsync(session.Id)).State);
    }

    [Fact]
    public async Task Sync_LeavesFailedSessionsAlone()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.CheckoutFailure = "Could not fetch the repository.";
        SessionResponse session;
        try
        {
            session = await _api.StartSessionAsync(repository.Id);
        }
        finally
        {
            factory.Runner.CheckoutFailure = null;
        }

        await SyncAsync();
        var synced = await GetSessionAsync(session.Id);

        Assert.Equal(SessionState.Failed, synced.State);
        Assert.Equal("Could not fetch the repository.", synced.FailureReason);
    }

    [Fact]
    public async Task Sync_ResumesASessionWhoseContainerCameBackAfterARestart()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.ExitContainer(session.Id);
        await SyncAsync();

        factory.Runner.RunContainer(session.Id, "Idle");
        await SyncAsync();
        var synced = await GetSessionAsync(session.Id);

        Assert.Equal(SessionState.Running, synced.State);
        Assert.Null(synced.EndedAt);
        Assert.Equal(SessionActivity.Idle, synced.Activity);
    }

    [Fact]
    public async Task Sync_KeepsAStoppedSessionStoppedWhileItsContainerIsDown()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.ExitContainer(session.Id);
        await SyncAsync();

        await SyncAsync();

        Assert.Equal(SessionState.Stopped, (await GetSessionAsync(session.Id)).State);
    }

    [Fact]
    public async Task Sync_DoesNotResumeASessionStoppedWhileTheRunnerWasAsked()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        factory.Runner.AfterListing = async () =>
        {
            factory.Runner.AfterListing = null;
            await _api.PostSessionAsync(session.Id, "stop");
        };

        await SyncAsync();

        Assert.Equal(SessionState.Stopped, (await GetSessionAsync(session.Id)).State);
    }

    [Fact]
    public async Task Sync_ReportsAContainerWithoutASessionOnce()
    {
        var orphan = Guid.NewGuid();
        factory.Runner.RunContainer(orphan);
        var report = factory.Services.GetRequiredService<OrphanedContainerReport>();
        try
        {
            await SyncAsync();

            Assert.Empty(report.Report([orphan]));
        }
        finally
        {
            factory.Runner.Containers.TryRemove(orphan, out _);
        }
    }

    [Fact]
    public async Task Sync_DoesNotReportContainersOfKnownSessions()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);

        await SyncAsync();

        Assert.Equal([session.Id], factory.Services.GetRequiredService<OrphanedContainerReport>().Report([session.Id]));
    }

    [Fact]
    public async Task Sync_NamesTheSessionAfterTheFirstMessageUnlessYouChoseAName()
    {
        var named = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        var chosen = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        await _api.Http.PatchAsJsonAsync($"/api/sessions/{chosen.Id}", new { name = "  My name  " }, Cancellation);
        factory.Runner.ReportTitle(named.Id, "Add dark mode");
        factory.Runner.ReportTitle(chosen.Id, "Add dark mode");

        await SyncAsync();
        var cleared = await _api.Http.PatchAsJsonAsync($"/api/sessions/{named.Id}", new { name = "" }, Cancellation);
        var tooLong = await _api.Http.PatchAsJsonAsync($"/api/sessions/{named.Id}", new { name = new string('x', 101) }, Cancellation);
        await SyncAsync();

        Assert.Equal("Add dark mode", (await GetSessionAsync(named.Id)).Name);
        Assert.Equal("My name", (await GetSessionAsync(chosen.Id)).Name);
        Assert.Null((await ApiClient.ReadAsync<SessionResponse>(cleared)).Name);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }
}
