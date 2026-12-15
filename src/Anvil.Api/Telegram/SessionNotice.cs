using Anvil.Api.Sessions;

namespace Anvil.Api.Telegram;

public enum SessionNoticeKind
{
    NeedsYou,
    Done,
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

        if (current is not { State: SessionState.Running } || previous?.Activity == current.Activity)
        {
            return null;
        }

        return current.Activity switch
        {
            SessionActivity.WaitingForInput => new SessionNotice(SessionNoticeKind.NeedsYou, current),
            SessionActivity.Idle when previous?.Activity == SessionActivity.Working => new SessionNotice(SessionNoticeKind.Done, current),
            _ => null,
        };
    }
}
