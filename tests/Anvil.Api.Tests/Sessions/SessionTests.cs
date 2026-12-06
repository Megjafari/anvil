using Anvil.Api.Sessions;
using Microsoft.Extensions.Time.Testing;

namespace Anvil.Api.Tests.Sessions;

public sealed class SessionTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_StartsInStartingState()
    {
        var session = Session.Create(Guid.NewGuid(), _time);

        Assert.Equal(SessionState.Starting, session.State);
        Assert.Equal(_time.GetUtcNow(), session.CreatedAt);
        Assert.Null(session.EndedAt);
    }

    [Fact]
    public void Stop_RecordsWhenTheSessionEnded()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.MarkRunning();
        _time.Advance(TimeSpan.FromMinutes(5));

        session.Stop(_time);

        Assert.Equal(SessionState.Stopped, session.State);
        Assert.Equal(_time.GetUtcNow(), session.EndedAt);
    }

    [Fact]
    public void Restart_ClearsTheEndAndFailure()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.Fail("boom", _time);

        session.Restart();

        Assert.Equal(SessionState.Starting, session.State);
        Assert.Null(session.EndedAt);
        Assert.Null(session.FailureReason);
    }

    [Fact]
    public void MarkRunning_IsOnlyAllowedWhileStarting()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.Stop(_time);

        Assert.Throws<InvalidOperationException>(session.MarkRunning);
    }

    [Fact]
    public void Restart_IsNotAllowedWhileRunning()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.MarkRunning();

        Assert.Throws<InvalidOperationException>(session.Restart);
    }

    [Fact]
    public void Fail_TruncatesLongReasons()
    {
        var session = Session.Create(Guid.NewGuid(), _time);

        session.Fail(new string('x', Session.FailureReasonMaxLength + 50), _time);

        Assert.Equal(Session.FailureReasonMaxLength, session.FailureReason?.Length);
    }

    [Fact]
    public void ObserveActivity_RecordsAChangeOnlyWhileRunning()
    {
        var session = Session.Create(Guid.NewGuid(), _time);

        Assert.False(session.ObserveActivity(SessionActivity.Working, _time));
        Assert.Null(session.Activity);

        session.MarkRunning();
        _time.Advance(TimeSpan.FromSeconds(30));

        Assert.True(session.ObserveActivity(SessionActivity.Working, _time));
        Assert.Equal(SessionActivity.Working, session.Activity);
        Assert.Equal(_time.GetUtcNow(), session.ActivityChangedAt);
    }

    [Fact]
    public void ObserveActivity_KeepsTheTimeWhenNothingChanged()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.MarkRunning();
        session.ObserveActivity(SessionActivity.WaitingForInput, _time);
        var changedAt = session.ActivityChangedAt;
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.False(session.ObserveActivity(SessionActivity.WaitingForInput, _time));
        Assert.Equal(changedAt, session.ActivityChangedAt);
    }

    [Fact]
    public void ResumeAfterRecovery_RunsAStoppedSessionAgain()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.MarkRunning();
        session.Stop(_time);

        Assert.True(session.ResumeAfterRecovery());
        Assert.Equal(SessionState.Running, session.State);
        Assert.Null(session.EndedAt);
    }

    [Fact]
    public void ResumeAfterRecovery_LeavesOtherStatesAlone()
    {
        var failed = Session.Create(Guid.NewGuid(), _time);
        failed.Fail("boom", _time);
        var starting = Session.Create(Guid.NewGuid(), _time);

        Assert.False(failed.ResumeAfterRecovery());
        Assert.False(starting.ResumeAfterRecovery());
        Assert.Equal(SessionState.Failed, failed.State);
        Assert.Equal(SessionState.Starting, starting.State);
    }

    [Fact]
    public void Stop_ClearsTheActivity()
    {
        var session = Session.Create(Guid.NewGuid(), _time);
        session.MarkRunning();
        session.ObserveActivity(SessionActivity.Working, _time);

        session.Stop(_time);

        Assert.Null(session.Activity);
        Assert.Null(session.ActivityChangedAt);
    }
}
