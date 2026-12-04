namespace Anvil.Api.Telegram;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    public string? BotToken { get; init; }

    public long? UserId { get; init; }

    public string? WebUrl { get; init; }

    public int NoticeDelayMinutes { get; init; } = 5;

    public TimeSpan NoticeDelay => TimeSpan.FromMinutes(NoticeDelayMinutes);

    public bool IsEnabled => !string.IsNullOrWhiteSpace(BotToken) && UserId is not null;

    public bool IsComplete => IsEnabled || (string.IsNullOrWhiteSpace(BotToken) && UserId is null);

    public bool HasValidWebUrl =>
        string.IsNullOrEmpty(WebUrl)
        || (Uri.TryCreate(WebUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
}
