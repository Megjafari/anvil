using System.Text.RegularExpressions;
using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Anvil.Api.Telegram;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Settings;

// The bot token is never sent back, only whether one is set.
public sealed record TelegramSettingsResponse(bool IsEditable, bool HasBotToken, long? UserId);

// Leave BotToken empty to keep the one that is set and change only the user id.
public sealed record TelegramSettingsRequest(string? BotToken, long? UserId);

public static partial class SettingsEndpoints
{
    public static RouteGroupBuilder MapSettingsEndpoints(this RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings");
        settings.MapGet("/notifications", GetNotifications);
        settings.MapPut("/notifications", SaveNotificationsAsync);
        settings.MapPost("/notifications/test", SendTestAsync);
        settings.MapGet("/sessions", GetSessionLimitsAsync);
        settings.MapPut("/sessions", SaveSessionLimitsAsync);
        settings.MapGet("/telegram", GetTelegramAsync);
        settings.MapPut("/telegram", SaveTelegramAsync);
        return api;
    }

    private static async Task<Ok<SessionLimitSettings>> GetSessionLimitsAsync(AnvilDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.ReadAsync<SessionLimitSettings>(SessionLimitSettings.Key, cancellationToken) ?? SessionLimitSettings.RunnerDefaults);

    // Each limit has a floor a session needs to start, and together they must fit on the server.
    // shortcut: the server is the node the runner runs on, as /server reads it; ask Kubernetes for the session node's
    // capacity if sessions and the runner ever run on different nodes.
    private static async Task<Results<Ok<SessionLimitSettings>, ValidationProblem, ProblemHttpResult>> SaveSessionLimitsAsync(
        SessionLimitSettings request,
        AnvilDbContext db,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        const long gib = 1024L * 1024 * 1024;
        RunnerServer server;
        try
        {
            server = await runner.GetServerAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            return TypedResults.Problem("The runner could not say how big the server is.", statusCode: StatusCodes.Status502BadGateway);
        }

        var errors = new Dictionary<string, string[]>();
        if (request.Cpus is { } cpus && (cpus < 0.25 || cpus > server.CpuCount))
        {
            errors[nameof(SessionLimitSettings.Cpus)] = [$"Between 0.25 and the server's {server.CpuCount} CPUs."];
        }

        if (request.MemoryBytes is < gib / 2 || request.DockerMemoryBytes is < gib / 2)
        {
            errors[nameof(SessionLimitSettings.MemoryBytes)] = ["A session and its Docker get at least 0.5 GiB each."];
        }
        else if ((request.MemoryBytes ?? 0) + (request.DockerMemoryBytes ?? 0) > server.MemoryTotalBytes)
        {
            errors[nameof(SessionLimitSettings.MemoryBytes)] =
                [$"Together they would need more than the server's {server.MemoryTotalBytes / (double)gib:0.#} GiB."];
        }

        if (request.DockerStorageBytes is { } storage && (storage < gib || storage > server.DiskTotalBytes))
        {
            errors[nameof(SessionLimitSettings.DockerStorageBytes)] = ["At least 1 GiB, and no more than the server's disk."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        await db.WriteAsync(SessionLimitSettings.Key, request, cancellationToken);
        return TypedResults.Ok(request);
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

    private static async Task<Results<Ok<TelegramSettingsResponse>, ProblemHttpResult>> GetTelegramAsync(
        TelegramSetupSource setup,
        CancellationToken cancellationToken)
    {
        try
        {
            await setup.LoadAsync(cancellationToken);
            return TypedResults.Ok(new TelegramSettingsResponse(setup.IsEditable, setup.Current is not null, setup.Current?.UserId));
        }
        catch (HttpRequestException)
        {
            return TypedResults.Problem("The runner could not say how Telegram is set up.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    // A bot token is digits, a colon and the secret, as BotFather gives it.
    private static async Task<Results<Ok<TelegramSettingsResponse>, ValidationProblem, Conflict<string>, ProblemHttpResult>> SaveTelegramAsync(
        TelegramSettingsRequest request,
        TelegramSetupSource setup,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        var token = string.IsNullOrWhiteSpace(request.BotToken) ? setup.Current?.BotToken : request.BotToken.Trim();
        var errors = new Dictionary<string, string[]>();
        if (token is null || !BotTokenPattern().IsMatch(token))
        {
            errors[nameof(TelegramSettingsRequest.BotToken)] = ["Paste the token BotFather gave you, like 123456:ABC-xyz."];
        }

        if (request.UserId is not > 0)
        {
            errors[nameof(TelegramSettingsRequest.UserId)] = ["Enter your Telegram user id, a number."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        try
        {
            await setup.SaveAsync(new TelegramSetup(token!, request.UserId!.Value), cancellationToken);
            return TypedResults.Ok(new TelegramSettingsResponse(setup.IsEditable, true, request.UserId));
        }
        catch (InvalidOperationException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(SettingsEndpoints)).LogWarning(exception, "Could not save the Telegram settings");
            return TypedResults.Problem("The runner could not save the Telegram settings.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> SendTestAsync(
        ITelegramClient client,
        TelegramSetupSource setup,
        CancellationToken cancellationToken)
    {
        if (setup.Current is not { UserId: var userId })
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

    [GeneratedRegex(@"^\d+:[A-Za-z0-9_-]+$")]
    private static partial Regex BotTokenPattern();
}
