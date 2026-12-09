using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Api.Tests.Telegram;

public sealed class TelegramBotTests(TelegramApiFactory factory) : IClassFixture<TelegramApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    private async Task SyncAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SessionStatusSync>().SyncAsync(Cancellation);
    }

    [Fact]
    public async Task Sessions_ListsWhatIsRunningForTheOwner()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-list");
        var session = await _api.StartSessionAsync(repository.Id);

        factory.Telegram.Receive(TelegramApiFactory.UserId, "/sessions");
        var (chatId, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.Equal(TelegramApiFactory.UserId, chatId);
        Assert.Contains($"telegram-list – Running ({session.Id.ToString("N")[^8..]})", text);
    }

    [Fact]
    public async Task Status_DescribesOneSessionByItsShortId()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-status");
        var session = await _api.StartSessionAsync(repository.Id);

        factory.Telegram.Receive(TelegramApiFactory.UserId, $"/status {session.Id.ToString("N")[^8..]}");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.StartsWith("telegram-status – Running", text);
        Assert.EndsWith($"https://anvil.example/sessions/{session.Id}", text);
    }

    [Fact]
    public async Task Status_TellsApartSessionsStartedTogether()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-together");
        await _api.StartSessionAsync(repository.Id);
        var second = await _api.StartSessionAsync(repository.Id);

        factory.Telegram.Receive(TelegramApiFactory.UserId, $"/status {second.Id.ToString("N")[^8..]}");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.Contains($"Session {second.Id.ToString("N")[^8..]}", text);
    }

    [Fact]
    public async Task Status_AsksForAnIdWhenItIsMissing()
    {
        factory.Telegram.Receive(TelegramApiFactory.UserId, "/status");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.StartsWith("Add the session id", text);
    }

    [Fact]
    public async Task Send_PassesTheRestOfTheMessageToTheSession()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-send");
        var session = await _api.StartSessionAsync(repository.Id);

        factory.Telegram.Receive(TelegramApiFactory.UserId, $"/send {session.Id.ToString("N")[^8..]} yes, go ahead\nand run the tests");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.Equal("Sent to telegram-send.", text);
        Assert.Contains((session.Id, "yes, go ahead\nand run the tests"), factory.Runner.Inputs);
    }

    [Fact]
    public async Task Send_RefusesASessionThatIsNotRunning()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-send-stopped");
        var session = await _api.StartSessionAsync(repository.Id);
        await _api.PostSessionAsync(session.Id, "stop");

        factory.Telegram.Receive(TelegramApiFactory.UserId, $"/send {session.Id.ToString("N")[^8..]} hello");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.Equal("telegram-send-stopped is not running.", text);
        Assert.DoesNotContain(factory.Runner.Inputs, input => input.SessionId == session.Id);
    }

    [Fact]
    public async Task Send_AsksForTheTextWhenItIsMissing()
    {
        factory.Telegram.Receive(TelegramApiFactory.UserId, "/send 764fd1e3");
        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.StartsWith("Add the session id and what to send", text);
    }

    [Fact]
    public async Task Messages_FromAnyoneElseAreIgnored()
    {
        factory.Telegram.Receive(TelegramApiFactory.UserId + 1, "/sessions");
        factory.Telegram.Receive(TelegramApiFactory.UserId, "/sessions", chatType: "group");
        factory.Telegram.Receive(TelegramApiFactory.UserId, "hello");

        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.StartsWith("Anvil tells you here", text);
    }

    [Fact]
    public async Task Notices_TellTheOwnerWhenASessionNeedsThemButNotWhenItIsDone()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-notice");
        var session = await _api.StartSessionAsync(repository.Id);

        factory.Runner.ReportActivity(session.Id, "Working");
        await SyncAsync();
        factory.Runner.ReportActivity(session.Id, "WaitingForInput");
        await SyncAsync();
        var needsYou = await factory.Telegram.NextSentAsync(Cancellation);
        factory.Runner.ReportActivity(session.Id, "Idle");
        await SyncAsync();
        factory.Telegram.Receive(TelegramApiFactory.UserId, "/help");
        var next = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.Equal((TelegramApiFactory.UserId, $"telegram-notice needs you.\nhttps://anvil.example/sessions/{session.Id}"), needsYou);
        Assert.StartsWith("Anvil tells you here", next.Text);
    }

    [Fact]
    public async Task Notices_TellTheOwnerWhyAStartFailed()
    {
        var repository = await _api.RegisterRepositoryAsync("telegram-failure");
        factory.Runner.CheckoutFailure = "Could not fetch the repository.";
        try
        {
            await _api.StartSessionAsync(repository.Id);
        }
        finally
        {
            factory.Runner.CheckoutFailure = null;
        }

        var (_, text) = await factory.Telegram.NextSentAsync(Cancellation);

        Assert.StartsWith("telegram-failure failed: Could not fetch the repository.", text);
    }
}
