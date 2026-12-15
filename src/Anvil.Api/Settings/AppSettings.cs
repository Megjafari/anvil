using System.Text.Json;
using Anvil.Api.Persistence;

namespace Anvil.Api.Settings;

// Reads and writes one setting of the settings table as JSON.
public static class AppSettings
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<T?> ReadAsync<T>(this AnvilDbContext db, string key, CancellationToken cancellationToken)
        where T : class =>
        await db.Settings.FindAsync([key], cancellationToken) is { } stored ? JsonSerializer.Deserialize<T>(stored.Value, Json) : null;

    public static async Task WriteAsync<T>(this AnvilDbContext db, string key, T value, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, Json);
        if (await db.Settings.FindAsync([key], cancellationToken) is { } stored)
        {
            stored.Value = json;
        }
        else
        {
            db.Settings.Add(new AppSetting { Key = key, Value = json });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
