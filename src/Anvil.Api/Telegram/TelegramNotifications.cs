using Anvil.Api.Sessions;
using Anvil.Api.Settings;

namespace Anvil.Api.Telegram;

public sealed class TelegramNotifications(NotificationSettingsStore settings, TimeProvider time) : ISessionObserver
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, SessionResponse> _lastSeen = [];
    private readonly Dictionary<Guid, PendingNotice> _pending = [];

    public Task SessionChangedAsync(SessionResponse session, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var notice = SessionNotice.Between(_lastSeen.GetValueOrDefault(session.Id), session);
            _lastSeen[session.Id] = session;
            _pending.Remove(session.Id);
            if (notice is not null && settings.Current.Sends(notice.Kind))
            {
                _pending[session.Id] = new PendingNotice(notice, time.GetUtcNow() + DelayFor(notice));
            }
        }

        return Task.CompletedTask;
    }

    public Task SessionDeletedAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _lastSeen.Remove(sessionId);
            _pending.Remove(sessionId);
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<SessionNotice> TakeDue()
    {
        var now = time.GetUtcNow();
        lock (_gate)
        {
            var due = _pending.Values.Where(pending => pending.DueAt <= now).OrderBy(pending => pending.DueAt).ToList();
            foreach (var pending in due)
            {
                _pending.Remove(pending.Notice.Session.Id);
            }

            return [.. due.Select(pending => pending.Notice)];
        }
    }

    private TimeSpan DelayFor(SessionNotice notice) =>
        notice.Kind == SessionNoticeKind.Failed ? TimeSpan.Zero : settings.Current.Delay;

    private sealed record PendingNotice(SessionNotice Notice, DateTimeOffset DueAt);
}
