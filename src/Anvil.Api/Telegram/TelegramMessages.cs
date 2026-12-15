using System.Text;
using Anvil.Api.Sessions;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Telegram;

public sealed class TelegramMessages(IOptions<TelegramOptions> options, TimeProvider time)
{
    public const int ShortIdLength = 8;

    public const string Help = """
        Anvil tells you here when a session has waited for your answer for a while, and when one fails to start.

        /sessions – what is running and what needs you
        /status <id> – one session, by the id /sessions shows
        /send <id> <text> – answer a session, as if typed in its terminal
        """;

    public static string ShortId(Guid sessionId) => sessionId.ToString("N")[^ShortIdLength..];

    public static string DescribeStatus(SessionResponse session) =>
        (session.State, session.Activity) switch
        {
            (SessionState.Running, SessionActivity.Working) => "Working",
            (SessionState.Running, SessionActivity.WaitingForInput) => "Needs you",
            (SessionState.Running, SessionActivity.Idle) => "Done",
            _ => session.State.ToString(),
        };

    public string Notice(SessionNotice notice, string repositoryName)
    {
        var name = Titled(repositoryName, notice.Session);
        var headline = notice.Kind switch
        {
            SessionNoticeKind.NeedsYou => $"{name} needs you.",
            SessionNoticeKind.Done => $"{name} is done.",
            _ => $"{name} failed: {notice.Session.FailureReason ?? "no reason given"}",
        };
        return WithLink(new StringBuilder(headline), notice.Session.Id).ToString();
    }

    public string SessionList(IReadOnlyList<SessionResponse> sessions, IReadOnlyDictionary<Guid, string> repositoryNames)
    {
        if (sessions.Count == 0)
        {
            return "No sessions are running.";
        }

        var text = new StringBuilder();
        foreach (var session in sessions)
        {
            text.Append(text.Length == 0 ? "" : "\n")
                .Append($"{Name(repositoryNames, session)} – {DescribeStatus(session)} ({ShortId(session.Id)})");
        }

        return text.ToString();
    }

    public string SessionDetails(SessionResponse session, string repositoryName)
    {
        var text = new StringBuilder()
            .Append($"{Titled(repositoryName, session)} – {DescribeStatus(session)}\n")
            .Append($"Session {ShortId(session.Id)}, started {Ago(session.CreatedAt)}");
        if (session.ActivityChangedAt is { } changedAt)
        {
            text.Append($"\nLast change {Ago(changedAt)}");
        }

        if (session.FailureReason is { } reason)
        {
            text.Append($"\n{reason}");
        }

        return WithLink(text, session.Id).ToString();
    }

    private static string Name(IReadOnlyDictionary<Guid, string> repositoryNames, SessionResponse session) =>
        Titled(repositoryNames.GetValueOrDefault(session.RepositoryId, "Unknown repository"), session);

    private static string Titled(string repositoryName, SessionResponse session) =>
        session.Name is { } name ? $"{repositoryName}: {name}" : repositoryName;

    private StringBuilder WithLink(StringBuilder text, Guid sessionId) =>
        options.Value.WebUrl is { Length: > 0 } webUrl
            ? text.Append($"\n{webUrl.TrimEnd('/')}/sessions/{sessionId}")
            : text;

    private string Ago(DateTimeOffset moment)
    {
        var elapsed = time.GetUtcNow() - moment;
        return elapsed switch
        {
            { TotalMinutes: < 1 } => "just now",
            { TotalHours: < 1 } => $"{(int)elapsed.TotalMinutes} min ago",
            { TotalDays: < 1 } => $"{(int)elapsed.TotalHours} h ago",
            _ => $"{(int)elapsed.TotalDays} d ago",
        };
    }
}
