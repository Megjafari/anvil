using Anvil.Runner.Sessions;
using Docker.DotNet.Models;

namespace Anvil.Runner.Tests.Docker;

public sealed class DockerSessionRuntimeTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task CommitAsync_CommitsOnlyWhatIsStagedAndPushGoesOnlyToTheSessionBranch()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        await session.ExecuteAsync("sh", "-c", """
            set -e
            git init -q --bare /tmp/origin.git
            cd /workspace && git remote set-url origin /tmp/origin.git && git switch -q -c elsewhere
            echo changed >> README && echo new > "new file.txt" && echo later > later.txt
            """);

        var staged = await session.Runtime.ChangeFilesAsync(session.Id, FileAction.Stage, ["README", "new file.txt"], Cancellation);
        var committed = await session.Runtime.CommitAsync(session.Id, "Change $(touch /tmp/injected) `x` \"quoted\"", Cancellation);
        var nothingStaged = await session.Runtime.CommitAsync(session.Id, "Nothing", Cancellation);
        var pushed = await session.Runtime.PushAsync(session.Id, Cancellation);

        Assert.True(staged?.Succeeded, staged?.Output);
        Assert.True(committed?.Succeeded, committed?.Output);
        Assert.False(nothingStaged?.Succeeded);
        Assert.True(pushed?.Succeeded, pushed?.Output);
        Assert.Equal(
            $"anvil/{session.Id}",
            (await session.ExecuteAsync("git", "-C", "/tmp/origin.git", "for-each-ref", "--format=%(refname:short)")).Trim());
        Assert.Equal(
            "Change $(touch /tmp/injected) `x` \"quoted\"",
            (await session.ExecuteAsync("git", "-C", "/workspace", "log", "-1", "--format=%s")).Trim());
        Assert.Equal("?? later.txt\n", await session.ExecuteAsync("git", "-C", "/workspace", "status", "--porcelain"));
        Assert.Equal("", await session.ExecuteAsync("sh", "-c", "ls /tmp/injected 2>/dev/null || true"));
    }

    [Fact]
    public async Task ChangeFilesAsync_UnstagesAndDiscardsChangedAndNewFiles()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        await session.ExecuteAsync("sh", "-c", """
            cd /workspace && echo changed >> README && echo new > "*.txt" && echo kept > kept.txt && git add --all
            """);

        var unstaged = await session.Runtime.ChangeFilesAsync(session.Id, FileAction.Unstage, ["kept.txt"], Cancellation);
        var diff = await session.Runtime.DiffAsync(session.Id, Cancellation);
        var discarded = await session.Runtime.ChangeFilesAsync(session.Id, FileAction.Discard, ["README", "*.txt"], Cancellation);

        Assert.True(unstaged?.Succeeded, unstaged?.Output);
        Assert.Equal(["*.txt", "README"], diff?.StagedPaths.Order(StringComparer.Ordinal));
        Assert.Equal(["kept.txt"], diff?.UnstagedPaths);
        Assert.True(discarded?.Succeeded, discarded?.Output);
        Assert.Equal("?? kept.txt\n", await session.ExecuteAsync("git", "-C", "/workspace", "status", "--porcelain"));
    }

    [Fact]
    public async Task PushAsync_ReportsWhyAPushFailed()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        await session.ExecuteAsync("git", "-C", "/workspace", "remote", "set-url", "origin", "/tmp/missing.git");

        var result = await session.Runtime.PushAsync(session.Id, Cancellation);

        Assert.False(result?.Succeeded);
        Assert.Contains("/tmp/missing.git", result?.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Runs_KeepBothStreamsAndTheExitCode()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        var started = await session.Runtime.StartRunAsync(session.Id, "Test", "pwd; echo \"it's $((1+1))\"; echo oops >&2; exit 3", Cancellation);
        var result = await FinishedAsync(session, started!.Value.Id);
        var listed = await session.Runtime.ListRunsAsync(session.Id, Cancellation);

        Assert.True(started.Value.Started);
        Assert.Equal((RunState.Finished, 3), (result.Run.State, result.Run.ExitCode));
        Assert.Equal("/workspace\nit's 2\noops\n", result.Output);
        Assert.False(result.IsTruncated);
        Assert.NotNull(result.Run.FinishedAt);
        Assert.Equal(result.Run, Assert.Single(listed ?? []));
        Assert.Null(await session.Runtime.ReadRunAsync(session.Id, Guid.NewGuid().ToString("N"), Cancellation));
    }

    [Fact]
    public async Task Runs_GoOneAtATimeAndStopWithWhatTheyStarted()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        var first = await session.Runtime.StartRunAsync(session.Id, "Build", "echo going; sleep 300 & wait", Cancellation);
        var second = await session.Runtime.StartRunAsync(session.Id, "Test", "echo never", Cancellation);
        var running = await session.Runtime.ReadRunAsync(session.Id, first!.Value.Id, Cancellation);
        var stopped = await session.Runtime.StopRunAsync(session.Id, first.Value.Id, Cancellation);
        var after = await session.Runtime.ReadRunAsync(session.Id, first.Value.Id, Cancellation);
        var third = await session.Runtime.StartRunAsync(session.Id, "Test", "true", Cancellation);

        Assert.False(second?.Started);
        Assert.Equal(RunState.Running, running?.Run.State);
        Assert.True(stopped);
        Assert.Equal((RunState.Interrupted, null), (after!.Run.State, after.Run.ExitCode));
        Assert.Equal("", await session.ExecuteAsync("sh", "-c", "pgrep -x sleep || true"));
        Assert.True(third?.Started);
    }

    [Fact]
    public async Task Runs_CutOffLongOutputAndKeepTheLatest()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();

        var started = await session.Runtime.StartRunAsync(session.Id, "Test", "seq 1 1000000; echo the end; exit 4", Cancellation);
        var result = await FinishedAsync(session, started!.Value.Id);

        Assert.True(result.IsTruncated);
        Assert.Equal(4, result.Run.ExitCode);
        Assert.InRange(result.Output.Length, 1, 256 * 1024);
    }

    private static async Task<RunOutput> FinishedAsync(DockerTestSession session, string runId)
    {
        while (true)
        {
            var run = await session.Runtime.ReadRunAsync(session.Id, runId, Cancellation);
            if (run is null or { Run.State: not RunState.Running })
            {
                return run ?? throw new InvalidOperationException("The run is gone.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), Cancellation);
        }
    }

    [Fact]
    public async Task StartAsync_ReportsAnImageItCannotPull()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        var failure = await Assert.ThrowsAsync<ImageUnavailableException>(
            () => session.Runtime.StartAsync(session.Id, DockerTestSession.PublicRepository, "ghcr.io/megjafari/anvil-no-such-image:main", SessionLimits.Default, Cancellation));

        Assert.Contains("anvil-no-such-image", failure.Message, StringComparison.Ordinal);
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
    }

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
            () => session.Runtime.StartAsync(session.Id, missing, session.Image, SessionLimits.Default, Cancellation));

        Assert.StartsWith($"Could not fetch {missing}.", failure.Message, StringComparison.Ordinal);
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
        Assert.Equal(0, await session.CheckoutContainerCountAsync());
    }

    [Fact]
    public async Task DiffAsync_ShowsCommittedChangedAndNewFilesWithoutStagingThem()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        Assert.Equal("", (await session.Runtime.DiffAsync(session.Id, Cancellation))?.Patch);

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
        Assert.Empty(diff?.StagedPaths ?? ["missing"]);
        Assert.Equal(["README", "new.txt"], diff?.UnstagedPaths);
        Assert.Equal(["test"], diff?.Commits.Select(commit => commit.Subject));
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
