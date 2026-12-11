using System.Text.Json;

namespace Anvil.Runner.Sessions;

internal static class ActivityReport
{
    public const string Path = "/home/agent/.anvil/activity.json";
    public const int MaximumBytes = 4096;
    public const int MaximumArchiveBytes = 16 * 1024;

    public const int TitleMaxLength = 100;

    // What Claude is doing, and the session's name from the first message, if the hooks wrote one.
    public static (SessionActivity? Activity, string? Title) Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                ? (Text(root, "activity") is { } activity ? ByName(activity) : null, Title(Text(root, "title")))
                : (null, null);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Title(string? title) =>
        string.IsNullOrWhiteSpace(title)
            ? null
            : new string([.. title.Trim().Where(character => !char.IsControl(character)).Take(TitleMaxLength)]);

    private static SessionActivity? ByName(string? name) =>
        Enum.GetValues<SessionActivity>()
            .Where(activity => activity.ToString() == name)
            .Cast<SessionActivity?>()
            .FirstOrDefault();
}
