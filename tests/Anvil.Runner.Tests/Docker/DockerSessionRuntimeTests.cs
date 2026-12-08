using Anvil.Runner.Sessions;
using Docker.DotNet.Models;

namespace Anvil.Runner.Tests.Docker;

public sealed class DockerSessionRuntimeTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Session_StartsListsStopsAndDeletesItsResources()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        var started = await session.StartAsync();
        var listed = await session.Runtime.ListAsync(Cancellation);
        var inspected = await session.Docker.Containers.InspectContainerAsync($"anvil-session-{session.Id}", Cancellation);

        Assert.Equal(SessionState.Running, started.State);
        Assert.Contains(listed, listedSession => listedSession.Id == session.Id);
        Assert.True(inspected.HostConfig?.ReadonlyRootfs);
        Assert.Equal(session.Network, inspected.HostConfig?.NetworkMode);
        Assert.Equal(RestartPolicyKind.OnFailure, inspected.HostConfig?.RestartPolicy?.Name);

        Assert.True(await session.Runtime.StopAsync(session.Id, Cancellation));
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
        Assert.Equal(2, await session.VolumeCountAsync());

        Assert.True(await session.Runtime.DeleteAsync(session.Id, Cancellation));
        Assert.Equal(0, await session.VolumeCountAsync());
    }

    [Fact]
    public async Task StartAsync_IsIdempotent()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        var first = await session.StartAsync();
        var second = await session.StartAsync();

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await session.Runtime.ListAsync(Cancellation), listedSession => listedSession.Id == session.Id);
    }

    [Fact]
    public async Task StartAsync_ChecksOutTheRepositoryOnTheSessionBranch()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        await session.StartAsync();

        Assert.Equal($"anvil/{session.Id}", (await session.ExecuteAsync("git", "-C", "/workspace", "branch", "--show-current")).Trim());
        Assert.Equal(
            DockerTestSession.PublicRepository.ToString(),
            (await session.ExecuteAsync("git", "-C", "/workspace", "remote", "get-url", "origin")).Trim());
        Assert.Equal(0, await session.CheckoutContainerCountAsync());
    }

    [Fact]
    public async Task StartAsync_KeepsTheWorkspaceWhenAStoppedSessionStartsAgain()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        await session.ExecuteAsync("touch", "/workspace/work-in-progress");

        await session.Runtime.StopAsync(session.Id, Cancellation);
        await session.StartAsync();

        Assert.Equal("/workspace/work-in-progress", (await session.ExecuteAsync("ls", "/workspace/work-in-progress")).Trim());
    }

    [Fact]
    public async Task StartAsync_ReportsWhyTheCheckoutFailedAndLeavesNothingRunning()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        var missing = DockerTestSession.Repository("https://github.com/octocat/this-repository-does-not-exist-anvil.git");

        var failure = await Assert.ThrowsAsync<CheckoutFailedException>(
            () => session.Runtime.StartAsync(session.Id, missing, Cancellation));

        Assert.StartsWith($"Could not fetch {missing}.", failure.Message, StringComparison.Ordinal);
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
        Assert.Equal(0, await session.CheckoutContainerCountAsync());
    }

    [Fact]
    public async Task DiffAsync_ShowsCommittedChangedAndNewFilesWithoutStagingThem()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        Assert.Equal(new SessionDiff("", false), await session.Runtime.DiffAsync(session.Id, Cancellation));

        await session.ExecuteAsync("sh", "-c", """
            cd /workspace && echo committed > committed.txt && git add . \
              && git -c user.name=t -c user.email=t@example.com commit -qm test && echo changed >> README && echo new > new.txt
            """);
        var diff = await session.Runtime.DiffAsync(session.Id, Cancellation);

        Assert.False(diff?.IsTruncated);
        Assert.Contains("+committed", diff?.Patch, StringComparison.Ordinal);
        Assert.Contains("+changed", diff?.Patch, StringComparison.Ordinal);
        Assert.Contains("+++ b/new.txt", diff?.Patch, StringComparison.Ordinal);
        Assert.Contains("?? new.txt", await session.ExecuteAsync("git", "-C", "/workspace", "status", "--short"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiffAsync_CutsOffAHugeDiff()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        await session.ExecuteAsync("sh", "-c", "yes line | head -n 500000 > /workspace/huge.txt");
        var diff = await session.Runtime.DiffAsync(session.Id, Cancellation);

        Assert.True(diff?.IsTruncated);
        Assert.Equal(512 * 1024, diff?.Patch.Length);
    }

    [Fact]
    public async Task FindAsync_ReportsWhatTheHooksWrote()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        await session.ExecuteAsync("anvil-activity", "WaitingForInput");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionActivity.WaitingForInput, found?.Activity);
    }

    [Fact]
    public async Task FindAsync_IgnoresAReportItCannotRead()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        await session.ExecuteAsync("sh", "-c", "mkdir -p ~/.anvil && echo nonsense > ~/.anvil/activity.json");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionState.Running, found?.State);
        Assert.Null(found?.Activity);
    }

    [Fact]
    public async Task FindAsync_IgnoresAnOversizedReport()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        await session.ExecuteAsync("sh", "-c", "mkdir -p ~/.anvil && head -c 1048576 /dev/zero > ~/.anvil/activity.json");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionState.Running, found?.State);
        Assert.Null(found?.Activity);
    }
}
