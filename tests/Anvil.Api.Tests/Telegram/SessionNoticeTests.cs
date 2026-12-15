using Anvil.Api.Sessions;
using Anvil.Api.Telegram;

namespace Anvil.Api.Tests.Telegram;

public sealed class SessionNoticeTests
{
    private static SessionResponse Session(SessionState state, SessionActivity? activity = null, string? failureReason = null) =>
        new(Guid.Empty, Guid.Empty, null, state, DateTimeOffset.UnixEpoch, null, failureReason, activity, null);

    [Fact]
    public void Between_NoticesWhenASessionStartsWaiting()
    {
        var notice = SessionNotice.Between(Session(SessionState.Running, SessionActivity.Working), Session(SessionState.Running, SessionActivity.WaitingForInput));

        Assert.Equal(SessionNoticeKind.NeedsYou, notice?.Kind);
    }

    [Fact]
    public void Between_NoticesWhenClaudeIsDone()
    {
        var notice = SessionNotice.Between(Session(SessionState.Running, SessionActivity.Working), Session(SessionState.Running, SessionActivity.Idle));

        Assert.Equal(SessionNoticeKind.Done, notice?.Kind);
    }

    [Fact]
    public void Between_StaysQuietWhenIdleAfterWaiting()
    {
        Assert.Null(SessionNotice.Between(Session(SessionState.Running, SessionActivity.WaitingForInput), Session(SessionState.Running, SessionActivity.Idle)));
    }

    [Fact]
    public void Between_StaysQuietWhenAFreshSessionIsIdle()
    {
        Assert.Null(SessionNotice.Between(Session(SessionState.Starting), Session(SessionState.Running, SessionActivity.Idle)));
        Assert.Null(SessionNotice.Between(null, Session(SessionState.Running, SessionActivity.Idle)));
    }

    [Fact]
    public void Between_StaysQuietWhenNothingChanged()
    {
        var waiting = Session(SessionState.Running, SessionActivity.WaitingForInput);

        Assert.Null(SessionNotice.Between(waiting, waiting));
    }

    [Fact]
    public void Between_StaysQuietWhileWorking()
    {
        Assert.Null(SessionNotice.Between(Session(SessionState.Running, SessionActivity.Idle), Session(SessionState.Running, SessionActivity.Working)));
    }

    [Fact]
    public void Between_NoticesAFailureOnce()
    {
        var failed = Session(SessionState.Failed, failureReason: "Could not fetch the repository.");

        Assert.Equal(SessionNoticeKind.Failed, SessionNotice.Between(Session(SessionState.Starting), failed)?.Kind);
        Assert.Null(SessionNotice.Between(failed, failed));
    }

    [Fact]
    public void Between_StaysQuietWhenStopped()
    {
        Assert.Null(SessionNotice.Between(Session(SessionState.Running, SessionActivity.Working), Session(SessionState.Stopped)));
    }
}
