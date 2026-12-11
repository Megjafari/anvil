using System.Globalization;

namespace Anvil.Runner.Sessions;

public sealed record SessionCheckpoint(string Id, string Label, DateTimeOffset CreatedAt);

// Status is git's letter: A, M, D or T, for what restoring does to the file.
public sealed record CheckpointFile(string Status, string Path);

public sealed record CheckpointChanges(int CommitsSince, IReadOnlyList<CheckpointFile> Files);

public sealed class CheckpointsUnavailableException()
    : InvalidOperationException("This session started from an older image. Stop and start it to use checkpoints.");

// Checkpoints are made by anvil-checkpoint in the agent image, which Claude Code's hook also calls before each message.
internal static class WorkspaceCheckpoints
{
    public const string SavedByYou = "Saved by you";

    private const string Outdated = "outdated";
    private const string Missing = "missing";
    private const string Restored = "restored";
    private const int MaximumOutputBytes = 256 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private const string Script = $$"""
        command -v anvil-checkpoint > /dev/null || { echo {{Outdated}}; exit 0; }
        exec anvil-checkpoint "$@"
        """;

    public static bool IsValidId(string? id) => id is { Length: > 0 and <= 20 } && id.All(char.IsAsciiDigit);

    public static async Task<IReadOnlyList<SessionCheckpoint>?> ListCheckpointsAsync(
        this ISessionRuntime runtime,
        SessionId id,
        CancellationToken cancellationToken) =>
        await RunAsync(runtime, id, ["list"], cancellationToken) is { } output
            ? [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Parse)]
            : null;

    // Null when the session is not running.
    public static async Task<string?> CreateCheckpointAsync(
        this ISessionRuntime runtime,
        SessionId id,
        CancellationToken cancellationToken) =>
        (await RunAsync(runtime, id, ["create", SavedByYou], cancellationToken))?.Trim() switch
        {
            null => null,
            var checkpointId when IsValidId(checkpointId) => checkpointId,
            _ => throw new InvalidOperationException("The checkpoint could not be saved in the session."),
        };

    // Null when the session is not running or has no such checkpoint.
    public static async Task<CheckpointChanges?> ReadCheckpointChangesAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string checkpointId,
        CancellationToken cancellationToken)
    {
        var output = await RunAsync(runtime, id, ["changes", checkpointId], cancellationToken);
        if (output is null || output.TrimEnd() == Missing)
        {
            return null;
        }

        var parts = output.Split('\n', 2);
        var fields = parts.Length == 2 ? parts[1].Split('\0') : [];
        var files = new List<CheckpointFile>();
        for (var index = 0; index + 1 < fields.Length; index += 2)
        {
            files.Add(new CheckpointFile(fields[index], fields[index + 1]));
        }

        return new CheckpointChanges(int.Parse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture), files);
    }

    // False when the session is not running or has no such checkpoint.
    public static async Task<bool> RestoreCheckpointAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string checkpointId,
        CancellationToken cancellationToken) =>
        (await RunAsync(runtime, id, ["restore", checkpointId], cancellationToken))?.Trim() switch
        {
            null or Missing => false,
            Restored => true,
            _ => throw new InvalidOperationException("The checkpoint could not be restored in the session."),
        };

    private static async Task<string?> RunAsync(
        ISessionRuntime runtime,
        SessionId id,
        IEnumerable<string> arguments,
        CancellationToken cancellationToken)
    {
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", Script, "sh", .. arguments],
            MaximumOutputBytes,
            Timeout,
            cancellationToken);
        return output?.Trim() == Outdated ? throw new CheckpointsUnavailableException() : output;
    }

    private static SessionCheckpoint Parse(string line) =>
        line.Split('\t', 2) is [var id, var label]
        && long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
            ? new SessionCheckpoint(id, label, DateTimeOffset.FromUnixTimeMilliseconds(milliseconds))
            : throw new InvalidOperationException("A checkpoint in the session could not be read.");
}
