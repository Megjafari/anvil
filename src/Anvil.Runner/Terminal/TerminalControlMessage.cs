using System.Text.Json;
using System.Text.Json.Serialization;

namespace Anvil.Runner.Terminal;

internal sealed record TerminalControlMessage(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("columns")] int Columns,
    [property: JsonPropertyName("rows")] int Rows)
{
    private const string ResizeType = "resize";

    public static bool TryReadResize(ReadOnlySpan<byte> json, out TerminalSize size)
    {
        size = default;
        return TryDeserialize(json) is { Type: ResizeType } message
            && TerminalSize.TryCreate(message.Columns, message.Rows, out size);
    }

    private static TerminalControlMessage? TryDeserialize(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize<TerminalControlMessage>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
