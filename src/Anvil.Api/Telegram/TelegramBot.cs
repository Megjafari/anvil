using Microsoft.Extensions.Options;

namespace Anvil.Api.Telegram;

public sealed class TelegramBot(
    ITelegramClient telegram,
    TelegramNotifications notifications,
    TelegramMessages messages,
    IServiceScopeFactory scopes,
    IOptions<TelegramOptions> options,
    TimeProvider time,
    ILogger<TelegramBot> logger) : BackgroundService
{
    public static readonly TimeSpan LongPollWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan NoticeCheckInterval = TimeSpan.FromSeconds(1);

    private long UserId => options.Value.UserId ?? throw new InvalidOperationException("The Telegram user id is not configured.");

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(SendNoticesAsync(stoppingToken), AnswerMessagesAsync(stoppingToken));

    private async Task SendNoticesAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(NoticeCheckInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var notice in notifications.TakeDue())
            {
                await SendNoticeAsync(notice, stoppingToken);
            }
        }
    }

    private async Task SendNoticeAsync(SessionNotice notice, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var name = await scope.ServiceProvider.GetRequiredService<TelegramCommands>()
                .RepositoryNameAsync(notice.Session.RepositoryId, stoppingToken);
            await telegram.SendMessageAsync(UserId, messages.Notice(notice, name), stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not send a Telegram notice for session {SessionId}", notice.Session.Id);
        }
    }

    private async Task AnswerMessagesAsync(CancellationToken stoppingToken)
    {
        long offset = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                foreach (var update in await telegram.GetUpdatesAsync(offset, LongPollWait, stoppingToken))
                {
                    offset = update.UpdateId + 1;
                    await AnswerAsync(update.Message, stoppingToken);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not read or answer Telegram messages");
                await Task.Delay(RetryDelay, time, stoppingToken);
            }
        }
    }

    private async Task AnswerAsync(TelegramMessage? message, CancellationToken stoppingToken)
    {
        if (message is not { Text: { } text, Chat.IsPrivate: true } || message.From?.Id != UserId)
        {
            logger.LogInformation("Ignored a Telegram message from user {TelegramUserId}", message?.From?.Id);
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var answer = await scope.ServiceProvider.GetRequiredService<TelegramCommands>().AnswerAsync(text, stoppingToken);
        await telegram.SendMessageAsync(message.Chat.Id, answer, stoppingToken);
    }
}
