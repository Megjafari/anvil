namespace Anvil.Api.Telegram;

public sealed class TelegramBot(
    ITelegramClient telegram,
    TelegramNotifications notifications,
    TelegramMessages messages,
    IServiceScopeFactory scopes,
    TelegramSetupSource setup,
    TimeProvider time,
    ILogger<TelegramBot> logger) : BackgroundService
{
    public static readonly TimeSpan LongPollWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan NoticeCheckInterval = TimeSpan.FromSeconds(1);

    private long UserId => setup.Current?.UserId ?? throw new InvalidOperationException("Telegram is not set up.");

    // Runs while Telegram is set up, and starts again whenever the token or the user id changes in the app.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await LoadSetupAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var changed = setup.Changed;
            using var running = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, changed);
            try
            {
                await (setup.Current is null
                    ? Task.Delay(Timeout.Infinite, running.Token)
                    : Task.WhenAll(SendNoticesAsync(running.Token), AnswerMessagesAsync(running.Token)));
            }
            catch (OperationCanceledException) when (changed.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("The Telegram settings changed");
            }
        }
    }

    // The runner may start after the API, so keep asking until it answers.
    private async Task LoadSetupAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                await setup.LoadAsync(stoppingToken);
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not read the Telegram settings from the runner");
                await Task.Delay(RetryDelay, time, stoppingToken);
            }
        }
    }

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
