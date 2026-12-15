using System.Globalization;

namespace Anvil.Runner.Sessions;

// Runs a build or test command in the session's container, next to Claude and not in its terminal. Each run is a
// directory in the session's home volume, so its output and result are there after a reconnect.
internal static class WorkspaceRuns
{
    public const int NameMaxLength = 50;
    public const int CommandMaxLength = 1000;
    public const int MaximumRuns = 20;

    private const int MaximumLogBytes = 5 * 1024 * 1024;
    private const int MaximumOutputBytes = 256 * 1024;
    private const string Started = "ok";
    private const string Busy = "busy";
    private const string Missing = "missing";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    // Ids, names and commands arrive as arguments, never as part of a script. A run is alive while its process still
    // carries the run's directory in its command line, so a reused process id after a restart does not count.
    private const string Functions = """
        runs="$HOME/.anvil/runs"
        alive() {
          [ ! -e "$runs/$1/exit" ] && pid=$(cat "$runs/$1/pid" 2>/dev/null) && grep -qF "$1" "/proc/$pid/cmdline" 2>/dev/null
        }
        describe() {
          if [ -e "$runs/$1/exit" ]; then state=Finished; elif alive "$1"; then state=Running; else state=Interrupted; fi
          printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$1" "$state" "$(cat "$runs/$1/exit" 2>/dev/null)" \
            "$(cat "$runs/$1/started")" "$(cat "$runs/$1/finished" 2>/dev/null)" "$(cat "$runs/$1/name")" "$(cat "$runs/$1/command")"
        }
        """;

    // The command gets its own process group, so stopping it also stops what it started. Output beyond the limit is
    // read and dropped, so a chatty command still finishes with its own exit code.
    private static readonly string StartScript = $$"""
        {{Functions}}
        mkdir -p "$runs" || exit 1
        last=$(ls -1r "$runs" | head -n 1)
        if [ -n "$last" ] && alive "$last"; then echo {{Busy}}; exit 0; fi
        ls -1r "$runs" | tail -n +{{MaximumRuns}} | while read -r old; do rm -rf "${runs:?}/$old"; done
        run="$runs/$1"
        mkdir "$run" || exit 1
        printf '%s' "$2" > "$run/name"
        printf '%s' "$3" > "$run/command"
        date +%s%3N > "$run/started"
        setsid bash -c '
          cd /workspace
          bash -c "$(cat "$0/command")" 2>&1 < /dev/null | { head -c {{MaximumLogBytes}}; cat > /dev/null; } > "$0/output"
          echo "${PIPESTATUS[0]}" > "$0/exit.tmp"
          date +%s%3N > "$0/finished"
          mv "$0/exit.tmp" "$0/exit"
        ' "$run" > /dev/null 2>&1 < /dev/null &
        echo $! > "$run/pid"
        echo {{Started}}
        """;

    private static readonly string ListScript = $$"""
        {{Functions}}
        [ -d "$runs" ] || exit 0
        ls -1r "$runs" | head -n {{MaximumRuns}} | while read -r run; do describe "$run"; done
        """;

    private static readonly string ReadScript = $$"""
        {{Functions}}
        [ -d "$runs/$1" ] || { echo {{Missing}}; exit 0; }
        describe "$1"
        wc -c < "$runs/$1/output" 2>/dev/null || echo 0
        tail -c {{MaximumOutputBytes}} "$runs/$1/output" 2>/dev/null
        """;

    private static readonly string StopScript = $$"""
        {{Functions}}
        [ -d "$runs/$1" ] || { echo {{Missing}}; exit 0; }
        alive "$1" || { echo {{Started}}; exit 0; }
        kill -s TERM -- "-$pid" 2>/dev/null
        for _ in 1 2 3 4 5 6 7 8 9 10; do alive "$1" || break; sleep 0.3; done
        alive "$1" && kill -s KILL -- "-$pid" 2>/dev/null
        echo {{Started}}
        """;

    // Read by Claude's run_build and run_test tools (agent/mcp.mjs). An empty file means no command.
    private const string CommandsScript = """
        mkdir -p "$HOME/.anvil/commands" && cd "$HOME/.anvil/commands" && printf '%s' "$1" > build && printf '%s' "$2" > test && echo ok
        """;

    public static async Task WriteRunCommandsAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string? build,
        string? test,
        CancellationToken cancellationToken)
    {
        if (await runtime.ReadCommandOutputAsync(id, ["sh", "-c", CommandsScript, "sh", build ?? "", test ?? ""], 64, Timeout, cancellationToken) is not { } output
            || output.Trim() != Started)
        {
            throw new InvalidOperationException("The run commands could not be written to the session.");
        }
    }

    public static bool IsValidText(string? text, int maximumLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= maximumLength && !text.Any(char.IsControl);

    public static bool IsValidId(string? id) => Guid.TryParseExact(id, "N", out _);

    // Null when the session is not running, false when another run is still going.
    public static async Task<(bool Started, string Id)?> StartRunAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string name,
        string command,
        CancellationToken cancellationToken)
    {
        // Version 7 ids sort by time, which is how the runs are listed.
        var runId = Guid.CreateVersion7().ToString("N");
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", StartScript, "sh", runId, name, command],
            maximumBytes: 64,
            Timeout,
            cancellationToken);
        return output?.Trim() switch
        {
            null => null,
            Started => (true, runId),
            Busy => (false, runId),
            _ => throw new InvalidOperationException("The run could not be started in the session."),
        };
    }

    public static async Task<IReadOnlyList<SessionRun>?> ListRunsAsync(
        this ISessionRuntime runtime,
        SessionId id,
        CancellationToken cancellationToken) =>
        await runtime.ReadCommandOutputAsync(id, ["sh", "-c", ListScript], MaximumOutputBytes, Timeout, cancellationToken) is { } output
            ? [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Parse)]
            : null;

    // Null when the session is not running or has no such run.
    public static async Task<RunOutput?> ReadRunAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string runId,
        CancellationToken cancellationToken)
    {
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", ReadScript, "sh", runId],
            MaximumOutputBytes + 4096,
            Timeout,
            cancellationToken);
        var parts = output?.Split('\n', 3);
        return parts is null or [Missing, ..]
            ? null
            : parts is [var run, var size, var log]
                ? new RunOutput(Parse(run), log, int.Parse(size, CultureInfo.InvariantCulture) > MaximumOutputBytes)
                : throw new InvalidOperationException("The run could not be read from the session.");
    }

    // False when the session is not running or has no such run.
    public static async Task<bool> StopRunAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string runId,
        CancellationToken cancellationToken) =>
        (await runtime.ReadCommandOutputAsync(id, ["sh", "-c", StopScript, "sh", runId], 64, Timeout, cancellationToken))?.Trim() == Started;

    private static SessionRun Parse(string line)
    {
        var fields = line.Split('\t', 7);
        return fields is [var id, var state, var exitCode, var startedAt, var finishedAt, var name, var command]
            ? new SessionRun(
                id,
                name,
                command,
                Enum.Parse<RunState>(state),
                int.TryParse(exitCode, NumberStyles.None, CultureInfo.InvariantCulture, out var code) ? code : null,
                At(startedAt) ?? DateTimeOffset.UnixEpoch,
                At(finishedAt))
            : throw new InvalidOperationException("A run in the session could not be read.");
    }

    private static DateTimeOffset? At(string milliseconds) =>
        long.TryParse(milliseconds, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? DateTimeOffset.FromUnixTimeMilliseconds(value)
            : null;
}
