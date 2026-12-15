using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class KubernetesSessionRuntimeTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task CommitAsync_CommitsOnlyWhatIsStagedAndPushGoesOnlyToTheSessionBranch()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await session.StartAsync();
        await session.ExecuteAsync("sh", "-c", """
            set -e
            git init -q --bare /tmp/origin.git
            cd /workspace && git remote set-url origin /tmp/origin.git && git switch -q -c elsewhere
            echo changed >> README && echo new > "new file.txt" && echo later > later.txt
            """);

        var staged = await session.Runtime.ChangeFilesAsync(session.Id, FileAction.Stage, ["README", "new file.txt"], Cancellation);
        var committed = await session.Runtime.CommitAsync(session.Id, "Change $(touch /tmp/injected) `x` \"quoted\"", Cancellation);
        var pushed = await session.Runtime.PushAsync(session.Id, Cancellation);

        Assert.True(staged?.Succeeded, staged?.Output);
        Assert.True(committed?.Succeeded, committed?.Output);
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
    public async Task PushAsync_ReportsWhyAPushFailed()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await session.StartAsync();
        await session.ExecuteAsync("git", "-C", "/workspace", "remote", "set-url", "origin", "/tmp/missing.git");

        var result = await session.Runtime.PushAsync(session.Id, Cancellation);

        Assert.False(result?.Succeeded);
        Assert.Contains("/tmp/missing.git", result?.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiffAsync_ShowsCommittedChangedAndNewFilesWithoutStagingThem()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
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
    }

    [Fact]
    public async Task Session_StartsListsStopsAndDeletesItsResources()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();

        var started = await WaitUntilRunningAsync(session, await session.StartAsync());
        var listed = await session.Runtime.ListAsync(Cancellation);

        Assert.Equal(SessionState.Running, started.State);
        Assert.Contains(listed, listedSession => listedSession.Id == session.Id);

        Assert.True(await session.Runtime.StopAsync(session.Id, Cancellation));
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
        Assert.Equal(2, await session.ClaimCountAsync());

        Assert.True(await session.Runtime.DeleteAsync(session.Id, Cancellation));
        Assert.Equal(0, await session.ClaimCountAsync());
    }

    [Fact]
    public async Task StartAsync_IsIdempotent()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();

        var first = await session.StartAsync();
        var second = await session.StartAsync();

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await session.Runtime.ListAsync(Cancellation), listedSession => listedSession.Id == session.Id);
    }

    [Fact]
    public async Task StartAsync_ChecksOutTheRepositoryOnTheSessionBranch()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();

        await WaitUntilRunningAsync(session, await session.StartAsync());

        Assert.Equal($"anvil/{session.Id}", (await session.ExecuteAsync("git", "-C", "/workspace", "branch", "--show-current")).Trim());
        Assert.Equal(
            KubernetesTestSession.PublicRepository.ToString(),
            (await session.ExecuteAsync("git", "-C", "/workspace", "remote", "get-url", "origin")).Trim());
        Assert.False(await session.CheckoutPodExistsAsync());
    }

    [Fact]
    public async Task StartAsync_KeepsTheWorkspaceWhenAStoppedSessionStartsAgain()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await WaitUntilRunningAsync(session, await session.StartAsync());
        await session.ExecuteAsync("touch", "/workspace/work-in-progress");

        await session.Runtime.StopAsync(session.Id, Cancellation);
        await WaitUntilRunningAsync(session, await session.StartAsync());

        Assert.Equal("/workspace/work-in-progress", (await session.ExecuteAsync("ls", "/workspace/work-in-progress")).Trim());
    }

    [Fact]
    public async Task StartAsync_StartsASessionAgainAfterClaudeCodeWasLeft()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await WaitUntilRunningAsync(session, await session.StartAsync());

        await session.ExecuteAsync("sh", "-c", "until pkill -x claude; do sleep 0.2; done");
        var exited = await WaitForStateAsync(session, SessionState.Exited);
        var restarted = await WaitUntilRunningAsync(session, await session.StartAsync());

        Assert.Equal(SessionState.Exited, exited?.State);
        Assert.Equal(SessionState.Running, restarted.State);
    }

    [Fact]
    public async Task StartAsync_ReportsWhyTheCheckoutFailedAndLeavesNothingRunning()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        var missing = KubernetesTestSession.Repository("https://github.com/octocat/this-repository-does-not-exist-anvil.git");

        var failure = await Assert.ThrowsAsync<CheckoutFailedException>(
            () => session.Runtime.StartAsync(session.Id, missing, session.Image, SessionLimits.Default, Cancellation));

        Assert.StartsWith($"Could not fetch {missing}.", failure.Message, StringComparison.Ordinal);
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
    }

    [Fact]
    public async Task FindAsync_ReportsWhatTheHooksWrote()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await WaitUntilRunningAsync(session, await session.StartAsync());

        await session.ExecuteAsync("sh", "-c", "anvil-activity WaitingForInput < /dev/null");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionActivity.WaitingForInput, found?.Activity);
    }

    [Fact]
    public async Task FindAsync_IgnoresAnOversizedReport()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await WaitUntilRunningAsync(session, await session.StartAsync());

        await session.ExecuteAsync("sh", "-c", "mkdir -p ~/.anvil && head -c 1048576 /dev/zero > ~/.anvil/activity.json");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionState.Running, found?.State);
        Assert.Null(found?.Activity);
    }

    [Fact]
    public async Task FindAsync_IgnoresAReportThatNeverEnds()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await WaitUntilRunningAsync(session, await session.StartAsync());

        await session.ExecuteAsync("sh", "-c", "mkdir -p ~/.anvil && rm -f ~/.anvil/activity.json && mkfifo ~/.anvil/activity.json");
        var found = await session.Runtime.FindAsync(session.Id, Cancellation);

        Assert.Equal(SessionState.Running, found?.State);
        Assert.Null(found?.Activity);
    }

    internal static async Task<Session> WaitUntilRunningAsync(KubernetesTestSession session, Session started) =>
        started.State == SessionState.Running
            ? started
            : await WaitForStateAsync(session, SessionState.Running) ?? started;

    private static async Task<Session?> WaitForStateAsync(KubernetesTestSession session, SessionState state)
    {
        var deadline = DateTime.UtcNow.AddMinutes(2);
        Session? found;
        while ((found = await session.Runtime.FindAsync(session.Id, Cancellation))?.State != state && DateTime.UtcNow < deadline)
        {
            await Task.Delay(500, Cancellation);
        }

        return found;
    }
}
