namespace Anvil.Runner.Sessions;

internal static class WorkspaceDiff
{
    public const int MaximumBytes = 512 * 1024;

    // Room for the path lists, which are not cut off.
    public const int MaximumCommits = 50;

    private const int MaximumOutputBytes = MaximumBytes + 1024 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private const string Complete = "complete";
    private const string Truncated = "truncated";

    // New files show up through a copy of the index, so the session's own staging area is left alone. The staged and
    // unstaged paths and the session's commits come first, one list per line with NUL between entries.
    // shortcut: a path with a line break in it breaks the lists, read them with a length prefix if that ever happens.
    private static readonly string Script = $$"""
        set -e
        cd /workspace
        dir=$(mktemp -d)
        trap 'rm -rf "$dir"' EXIT
        git diff --cached --name-only --no-renames -z > "$dir/staged"
        { git diff --name-only --no-renames -z && git ls-files --others --exclude-standard -z; } > "$dir/unstaged"
        cp "$(git rev-parse --git-path index)" "$dir/index" 2>/dev/null || true
        export GIT_INDEX_FILE="$dir/index"
        git add --intent-to-add --ignore-errors . 2>/dev/null || true
        base=$(git merge-base HEAD origin/HEAD 2>/dev/null || git rev-parse --quiet --verify HEAD || git hash-object -t tree /dev/null)
        git log -n {{MaximumCommits}} --format='%h%x09%s%x00' "$base..HEAD" -- > "$dir/commits" 2>/dev/null || : > "$dir/commits"
        { git -c core.quotePath=false diff --no-color --no-ext-diff --no-textconv --src-prefix=a/ --dst-prefix=b/ "$base" -- \
          || touch "$dir/failed"; } | head -c {{MaximumBytes + 1}} > "$dir/diff"
        if [ "$(wc -c < "$dir/diff")" -gt {{MaximumBytes}} ]; then echo {{Truncated}}
        elif [ -e "$dir/failed" ]; then exit 1
        else echo {{Complete}}; fi
        cat "$dir/staged" && echo
        cat "$dir/unstaged" && echo
        tr -d '\n' < "$dir/commits" && echo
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
        var parts = output?.Split('\n', 5);
        return parts is [Complete or Truncated, var staged, var unstaged, var commits, var patch]
            ? new SessionDiff(patch, parts[0] == Truncated, Paths(staged), Paths(unstaged), Commits(commits))
            : throw new InvalidOperationException("The session's changes could not be read.");
    }

    private static List<SessionCommit> Commits(string list) =>
        [.. list.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 2))
            .Select(fields => new SessionCommit(fields[0], fields.Length > 1 ? fields[1] : ""))];

    private static List<string> Paths(string list) =>
        [.. list.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal)];
}
