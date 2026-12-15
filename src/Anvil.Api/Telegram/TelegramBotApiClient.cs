using System.Net.Http.Json;
using System.Text.Json;

namespace Anvil.Api.Telegram;

public sealed class TelegramBotApiClient(HttpClient http, TelegramSetupSource setup) : ITelegramClient
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };


    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset, TimeSpan wait, CancellationToken cancellationToken) =>
        await CallAsync<TelegramUpdate[]>(
            "getUpdates",
            new { offset, timeout = (int)wait.TotalSeconds, allowed_updates = new[] { "message" } },
            cancellationToken);

    public Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken) =>
        CallAsync<JsonElement>(
            "sendMessage",
            new { chat_id = chatId, text, link_preview_options = new { is_disabled = true } },
            cancellationToken);

    private async Task<T> CallAsync<T>(string method, object request, CancellationToken cancellationToken)
    {
        var botToken = setup.Current?.BotToken ?? throw new InvalidOperationException("Telegram is not set up.");
        using var response = await http.PostAsJsonAsync($"https://api.telegram.org/bot{botToken}/{method}", request, Json, cancellationToken);
        var reply = await response.Content.ReadFromJsonAsync<TelegramReply<T>>(Json, cancellationToken);
        return reply is { Ok: true, Result: { } result }
            ? result
            : throw new HttpRequestException(
                $"Telegram {method} failed with {(int)response.StatusCode}: {reply?.Description ?? "no description"}",
                inner: null,
                response.StatusCode);
    }

    private sealed record TelegramReply<T>(bool Ok, T? Result, string? Description);
}
