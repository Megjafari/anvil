using Anvil.Api.Sessions;
using Anvil.Api.Telegram;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Anvil.Api.Tests.Telegram;

public sealed class TelegramMessagesTests
{
    private static readonly Guid SessionId = Guid.Parse("01a24304-d87f-7dc0-9ab4-06ae764fd1e3");
    private static readonly Guid RepositoryId = Guid.Parse("01a24303-d121-7077-b782-6a6c97f915ea");
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static TelegramMessages Messages(string? webUrl = "https://anvil.example/") =>
        new(Options.Create(new TelegramOptions { WebUrl = webUrl }), new FakeTimeProvider(Now));

    private static SessionResponse Session(SessionState state, SessionActivity? activity = null, string? failureReason = null, string? name = null) =>
        new(SessionId, RepositoryId, name, state, Now.AddMinutes(-12), null, failureReason, activity, activity is null ? null : Now.AddMinutes(-3));

    [Fact]
    public void Notice_NamesTheRepositoryAndLinksToTheSession()
    {
        var text = Messages().Notice(new SessionNotice(SessionNoticeKind.NeedsYou, Session(SessionState.Running, SessionActivity.WaitingForInput)), "anvil");

        Assert.Equal($"anvil needs you.\nhttps://anvil.example/sessions/{SessionId}", text);
    }

    [Fact]
    public void Notice_AddsTheSessionsName()
    {
        var text = Messages(webUrl: null).Notice(
            new SessionNotice(SessionNoticeKind.NeedsYou, Session(SessionState.Running, SessionActivity.WaitingForInput, name: "Add dark mode")),
            "anvil");

        Assert.Equal("anvil: Add dark mode needs you.", text);
    }

    [Fact]
    public void Notice_GivesTheFailureReasonWithoutALinkWhenNoWebUrlIsSet()
    {
        var text = Messages(webUrl: null).Notice(
            new SessionNotice(SessionNoticeKind.Failed, Session(SessionState.Failed, failureReason: "Could not fetch the repository.")),
            "anvil");

        Assert.Equal("anvil failed: Could not fetch the repository.", text);
    }

    [Fact]
    public void SessionList_ShowsStatusAndShortId()
    {
        var text = Messages().SessionList(
            [Session(SessionState.Running, SessionActivity.WaitingForInput), Session(SessionState.Starting)],
            new Dictionary<Guid, string> { [RepositoryId] = "anvil" });

        Assert.Equal("anvil – Needs you (764fd1e3)\nanvil – Starting (764fd1e3)", text);
    }

    [Fact]
    public void SessionList_SaysWhenNothingRuns()
    {
        Assert.Equal("No sessions are running.", Messages().SessionList([], new Dictionary<Guid, string>()));
    }

    [Fact]
    public void SessionDetails_ShowsAgesAndLink()
    {
        var text = Messages().SessionDetails(Session(SessionState.Running, SessionActivity.Working), "anvil");

        Assert.Equal(
            $"anvil – Working\nSession 764fd1e3, started 12 min ago\nLast change 3 min ago\nhttps://anvil.example/sessions/{SessionId}",
            text);
    }
}
