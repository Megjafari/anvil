using Anvil.Api.Sessions;
using Anvil.Api.Settings;
using Anvil.Api.Telegram;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Anvil.Api.Tests.Telegram;

public sealed class TelegramNotificationsTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));
    private readonly TelegramNotifications _notifications;
    private readonly Guid _sessionId = Guid.CreateVersion7();

    public TelegramNotificationsTests() =>
        _notifications = new TelegramNotifications(_settings, _time);

    private readonly NotificationSettingsStore _settings = new(Options.Create(new TelegramOptions { NoticeDelayMinutes = 5 }));

    private Task ChangeAsync(SessionState state, SessionActivity? activity = null, string? failureReason = null) =>
        _notifications.SessionChangedAsync(
            new SessionResponse(_sessionId, Guid.Empty, null, state, _time.GetUtcNow(), null, failureReason, activity, null),
            Cancellation);

    [Fact]
    public async Task NeedsYou_IsSentOnlyAfterTheSessionHasWaitedFiveMinutes()
    {
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);

        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.Empty(_notifications.TakeDue());

        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SessionNoticeKind.NeedsYou, Assert.Single(_notifications.TakeDue()).Kind);
        Assert.Empty(_notifications.TakeDue());
    }

    [Fact]
    public async Task Answering_InTimeMeansNoNotice()
    {
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);
        _time.Advance(TimeSpan.FromMinutes(3));

        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        _time.Advance(TimeSpan.FromMinutes(10));

        Assert.Empty(_notifications.TakeDue());
    }

    [Fact]
    public async Task WaitingAgain_StartsTheWaitOver()
    {
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);
        _time.Advance(TimeSpan.FromMinutes(4));
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);

        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.Empty(_notifications.TakeDue());

        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SessionNoticeKind.NeedsYou, Assert.Single(_notifications.TakeDue()).Kind);
    }

    [Fact]
    public async Task Done_IsSentAfterTheDelayUnlessClaudeStartsAgain()
    {
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.Idle);
        _time.Advance(TimeSpan.FromMinutes(4));
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Empty(_notifications.TakeDue());

        await ChangeAsync(SessionState.Running, SessionActivity.Idle);
        _time.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(SessionNoticeKind.Done, Assert.Single(_notifications.TakeDue()).Kind);
    }

    [Fact]
    public async Task Failure_IsSentAtOnce()
    {
        await ChangeAsync(SessionState.Starting);
        await ChangeAsync(SessionState.Failed, failureReason: "Could not fetch the repository.");

        Assert.Equal(SessionNoticeKind.Failed, Assert.Single(_notifications.TakeDue()).Kind);
    }

    [Fact]
    public async Task StoppingOrDeleting_CancelsAWaitingNotice()
    {
        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);
        await ChangeAsync(SessionState.Stopped);
        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(_notifications.TakeDue());

        await ChangeAsync(SessionState.Starting);
        await ChangeAsync(SessionState.Failed, failureReason: "Could not fetch the repository.");
        await _notifications.SessionDeletedAsync(_sessionId, Cancellation);

        Assert.Empty(_notifications.TakeDue());
    }

    [Fact]
    public async Task AKindTurnedOff_IsNeverSent()
    {
        _settings.Use(new NotificationSettings(NeedsYou: true, Done: false, Failed: true, DelayMinutes: 5));

        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.Idle);
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Empty(_notifications.TakeDue());
    }

    [Fact]
    public async Task TheChosenWait_AppliesToTheNextNotice()
    {
        _settings.Use(new NotificationSettings(NeedsYou: true, Done: true, Failed: true, DelayMinutes: 1));

        await ChangeAsync(SessionState.Running, SessionActivity.Working);
        await ChangeAsync(SessionState.Running, SessionActivity.WaitingForInput);
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(SessionNoticeKind.NeedsYou, Assert.Single(_notifications.TakeDue()).Kind);
    }
}
