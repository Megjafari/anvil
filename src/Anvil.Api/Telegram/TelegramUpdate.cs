namespace Anvil.Api.Telegram;

public sealed record TelegramUpdate(long UpdateId, TelegramMessage? Message);

public sealed record TelegramMessage(long MessageId, TelegramUser? From, TelegramChat Chat, string? Text);

public sealed record TelegramUser(long Id);

public sealed record TelegramChat(long Id, string Type)
{
    public bool IsPrivate => Type == "private";
}
