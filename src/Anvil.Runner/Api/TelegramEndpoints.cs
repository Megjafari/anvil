using Anvil.Runner.Telegram;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

// BotToken is null when nothing is set, so the API falls back to its own environment.
public sealed record TelegramSettings(bool IsEditable, string? BotToken, long? UserId);

public sealed record TelegramSettingsRequest(string? BotToken, long? UserId);

public static class TelegramEndpoints
{
    public static RouteGroupBuilder MapTelegramEndpoints(this RouteGroupBuilder telegram)
    {
        telegram.MapGet("/", async Task<Ok<TelegramSettings>> (ITelegramStore store, CancellationToken cancellationToken) =>
        {
            var setup = await store.GetAsync(cancellationToken);
            return TypedResults.Ok(new TelegramSettings(store.IsEditable, setup?.BotToken, setup?.UserId));
        });
        telegram.MapPut("/", SetAsync);
        return telegram;
    }

    private static async Task<Results<NoContent, ValidationProblem, Conflict<string>>> SetAsync(
        TelegramSettingsRequest body,
        ITelegramStore store,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.BotToken) || body.UserId is not > 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["botToken"] = ["Enter the bot token and your user id."] });
        }

        try
        {
            await store.SetAsync(new TelegramSetup(body.BotToken.Trim(), body.UserId.Value), cancellationToken);
            return TypedResults.NoContent();
        }
        catch (InvalidOperationException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
    }
}
