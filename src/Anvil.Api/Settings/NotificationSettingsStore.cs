using Anvil.Api.Persistence;
using Anvil.Api.Telegram;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Settings;

// Kept in memory, since every session change asks it, and in the database, so a restart keeps what you chose.
// Until you choose, every notice is on with the configured delay.
public sealed class NotificationSettingsStore(IOptions<TelegramOptions> telegram)
{
    public const string Key = "notifications";

    private volatile NotificationSettings _current = new(true, true, true, telegram.Value.NoticeDelayMinutes);

    public NotificationSettings Current => _current;

    public async Task LoadAsync(AnvilDbContext db, CancellationToken cancellationToken)
    {
        if (await db.ReadAsync<NotificationSettings>(Key, cancellationToken) is { IsValid: true } settings)
        {
            _current = settings;
        }
    }

    public async Task SaveAsync(AnvilDbContext db, NotificationSettings settings, CancellationToken cancellationToken)
    {
        await db.WriteAsync(Key, settings, cancellationToken);
        Use(settings);
    }

    internal void Use(NotificationSettings settings) => _current = settings;
}
