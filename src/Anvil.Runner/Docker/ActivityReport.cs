using System.Text.Json;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal static class ActivityReport
{
    public const string Path = "/home/agent/.anvil/activity.json";
    public const int MaximumBytes = 4096;
    public const int MaximumArchiveBytes = 16 * 1024;

    public static SessionActivity? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("activity", out var activity)
                && activity.ValueKind == JsonValueKind.String
                    ? ByName(activity.GetString())
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static SessionActivity? ByName(string? name) =>
        Enum.GetValues<SessionActivity>()
            .Where(activity => activity.ToString() == name)
            .Cast<SessionActivity?>()
            .FirstOrDefault();
}
