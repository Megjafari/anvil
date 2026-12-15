using Anvil.Api.Persistence;
using Anvil.Api.Telegram;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Settings;

public static class SettingsEndpoints
{
    public static RouteGroupBuilder MapSettingsEndpoints(this RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings");
        settings.MapGet("/notifications", GetNotifications);
        settings.MapPut("/notifications", SaveNotificationsAsync);
        settings.MapPost("/notifications/test", SendTestAsync);
        return api;
    }

    private static Ok<NotificationSettings> GetNotifications(NotificationSettingsStore store) => TypedResults.Ok(store.Current);

    private static async Task<Results<Ok<NotificationSettings>, ValidationProblem>> SaveNotificationsAsync(
        NotificationSettings request,
        NotificationSettingsStore store,
        AnvilDbContext db,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(NotificationSettings.DelayMinutes)] = [$"The wait is 0 to {NotificationSettings.DelayMaxMinutes} minutes."],
            });
        }

        await store.SaveAsync(db, request, cancellationToken);
        return TypedResults.Ok(store.Current);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> SendTestAsync(
        IServiceProvider services,
        IOptions<TelegramOptions> telegram,
        CancellationToken cancellationToken)
    {
        if (services.GetService<ITelegramClient>() is not { } client || telegram.Value.UserId is not { } userId)
        {
            return TypedResults.Problem("Telegram is not set up.", statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            await client.SendMessageAsync(userId, "A test from Anvil. Notices reach you here.", cancellationToken);
            return TypedResults.NoContent();
        }
        catch (HttpRequestException)
        {
            return TypedResults.Problem("Telegram did not take the message. Check the bot token and your user id.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
