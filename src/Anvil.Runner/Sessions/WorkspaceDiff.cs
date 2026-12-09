namespace Anvil.Runner.Sessions;

internal static class WorkspaceDiff
{
    public const int MaximumBytes = 512 * 1024;

    private const int MaximumOutputBytes = MaximumBytes + 64;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private const string Complete = "complete";
    private const string Truncated = "truncated";

    // New files show up through a copy of the index, so the session's own staging area is left alone.
    private static readonly string Script = $$"""
        set -e
        cd /workspace
        dir=$(mktemp -d)
        trap 'rm -rf "$dir"' EXIT
        cp "$(git rev-parse --git-path index)" "$dir/index" 2>/dev/null || true
        export GIT_INDEX_FILE="$dir/index"
        git add --intent-to-add --ignore-errors . 2>/dev/null || true
        base=$(git merge-base HEAD origin/HEAD 2>/dev/null || git rev-parse --quiet --verify HEAD || git hash-object -t tree /dev/null)
        { git -c core.quotePath=false diff --no-color --no-ext-diff --no-textconv --src-prefix=a/ --dst-prefix=b/ "$base" -- \
          || touch "$dir/failed"; } | head -c {{MaximumBytes + 1}} > "$dir/diff"
        if [ "$(wc -c < "$dir/diff")" -gt {{MaximumBytes}} ]; then echo {{Truncated}}
        elif [ -e "$dir/failed" ]; then exit 1
        else echo {{Complete}}; fi
        head -c {{MaximumBytes}} "$dir/diff"
        """;

    public static async Task<SessionDiff?> DiffAsync(
        this ISessionRuntime runtime,
        SessionId id,
        CancellationToken cancellationToken) =>
        await runtime.ReadCommandOutputAsync(id, ["sh", "-c", Script], MaximumOutputBytes, Timeout, cancellationToken) is { } output
            ? Parse(output)
            : null;

    private static SessionDiff Parse(string? output)
    {
        var parts = output?.Split('\n', 2);
        return parts is [Complete or Truncated, _]
            ? new SessionDiff(parts[1], parts[0] == Truncated)
            : throw new InvalidOperationException("The session's changes could not be read.");
    }
}
