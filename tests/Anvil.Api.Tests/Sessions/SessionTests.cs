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
}
