using Anvil.Api.Telegram;

namespace Anvil.Api.Settings;

public sealed record NotificationSettings(bool NeedsYou, bool Done, bool Failed, int DelayMinutes)
{
    public const int DelayMaxMinutes = 24 * 60;

    public TimeSpan Delay => TimeSpan.FromMinutes(DelayMinutes);

    public bool IsValid => DelayMinutes is >= 0 and <= DelayMaxMinutes;

    public bool Sends(SessionNoticeKind kind) => kind switch
    {
        SessionNoticeKind.NeedsYou => NeedsYou,
        SessionNoticeKind.Done => Done,
        SessionNoticeKind.Failed => Failed,
        _ => false,
    };
}
