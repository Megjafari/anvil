namespace Anvil.Runner.Telegram;

public sealed record TelegramSetup(string BotToken, long UserId);

// The Telegram bot token and user id set in the app. The API's bot reads them from here, so the token leaves the runner
// only towards the API, which already holds the runner's key.
public interface ITelegramStore
{
    bool IsEditable { get; }

    Task<TelegramSetup?> GetAsync(CancellationToken cancellationToken);

    // Throws InvalidOperationException when the store is not editable.
    Task SetAsync(TelegramSetup setup, CancellationToken cancellationToken);
}

// Docker runners keep nothing; the API then uses the Telegram settings from its own environment.
public sealed class NoTelegramStore : ITelegramStore
{
    public bool IsEditable => false;

    public Task<TelegramSetup?> GetAsync(CancellationToken cancellationToken) => Task.FromResult<TelegramSetup?>(null);

    public Task SetAsync(TelegramSetup setup, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This runner cannot keep Telegram settings. Set them in the API's environment.");
}
