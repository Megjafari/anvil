using System.Threading.Channels;
using Anvil.Api.Telegram;

namespace Anvil.Api.Tests.Infrastructure;

internal sealed class FakeTelegramClient : ITelegramClient
{
    private readonly Channel<TelegramUpdate> _incoming = Channel.CreateUnbounded<TelegramUpdate>();
    private long _nextUpdateId = 1;

    public Channel<(long ChatId, string Text)> Sent { get; } = Channel.CreateUnbounded<(long, string)>();

    public void Receive(long fromUserId, string text, string chatType = "private") =>
        _incoming.Writer.TryWrite(new TelegramUpdate(
            Interlocked.Increment(ref _nextUpdateId),
            new TelegramMessage(1, new TelegramUser(fromUserId), new TelegramChat(fromUserId, chatType), text)));

    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset, TimeSpan wait, CancellationToken cancellationToken) =>
        [await _incoming.Reader.ReadAsync(cancellationToken)];

    public Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        Sent.Writer.TryWrite((chatId, text));
        return Task.CompletedTask;
    }

    public async Task<(long ChatId, string Text)> NextSentAsync(CancellationToken cancellationToken) =>
        await Sent.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
}
