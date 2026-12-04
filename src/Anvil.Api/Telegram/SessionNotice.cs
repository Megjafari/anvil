using Anvil.Api.Sessions;

namespace Anvil.Api.Telegram;

public enum SessionNoticeKind
{
    NeedsYou,
    Failed,
}

public sealed record SessionNotice(SessionNoticeKind Kind, SessionResponse Session)
{
    public static SessionNotice? Between(SessionResponse? previous, SessionResponse current)
    {
        if (current.State == SessionState.Failed)
        {
            return previous?.State == SessionState.Failed ? null : new SessionNotice(SessionNoticeKind.Failed, current);
        }

        return current is { State: SessionState.Running, Activity: SessionActivity.WaitingForInput }
            && previous?.Activity != SessionActivity.WaitingForInput
                ? new SessionNotice(SessionNoticeKind.NeedsYou, current)
                : null;
    }
}
