using System.Text.Json.Serialization;

namespace Anvil.Runner.Sessions;

[JsonConverter(typeof(JsonStringEnumConverter<FileAction>))]
public enum FileAction
{
    Stage,
    Unstage,
    Discard,
}

internal static class WorkspaceGit
{
    public const int MessageMaxLength = 2000;
    public const int MaximumPaths = 1000;

    private const int MaximumOutputBytes = 4096;
    private const string Succeeded = "ok";
    private const string Failed = "failed";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    // Messages, branches and paths arrive as arguments, never as part of a script, and paths reach git as literal pathspecs.
    private const string LiteralPaths = """for path; do set -- "$@" ":(literal)$path"; shift; done""";
    private const string Stage = $"""{LiteralPaths}; git add --all -- "$@" """;
    private const string Unstage = $"""{LiteralPaths}; git restore --staged -- "$@" """;

    // Back to the last commit; a file that commit does not have is removed.
    private const string Discard = """
        for path; do
          if git cat-file -e "HEAD:$path" 2>/dev/null; then git restore --source=HEAD --staged --worktree -- ":(literal)$path" || exit 1
          else git rm -q --cached --ignore-unmatch -- ":(literal)$path" && rm -f -- "$path" || exit 1; fi
        done
        """;

    private const string Commit = """git commit --quiet --message "$1" """;

    // Pushing to the session's own branch, whatever is checked out, keeps a session from ever pushing to the default branch.
    private const string Push = """git push --quiet origin "HEAD:refs/heads/$1" """;

    public static bool IsValidPath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && !path.StartsWith('/')
        && !path.Contains('\0', StringComparison.Ordinal)
        && !path.Contains('\n', StringComparison.Ordinal)
        && !path.Split('/').Contains("..");

    public static Task<GitResult?> ChangeFilesAsync(
        this ISessionRuntime runtime,
        SessionId id,
        FileAction action,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        var script = action switch
        {
            FileAction.Stage => Stage,
            FileAction.Unstage => Unstage,
            _ => Discard,
        };
        return runtime.RunAsync(id, script, paths, cancellationToken);
    }

    public static Task<GitResult?> CommitAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string message,
        CancellationToken cancellationToken) =>
        runtime.RunAsync(id, Commit, [message], cancellationToken);

    public static async Task<PushResult?> PushAsync(this ISessionRuntime runtime, SessionId id, CancellationToken cancellationToken)
    {
        var branch = SessionNaming.BranchName(id);
        return await runtime.RunAsync(id, Push, [branch], cancellationToken) is { } result
            ? new PushResult(result.Succeeded, branch, result.Output)
            : null;
    }

    private static async Task<GitResult?> RunAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string body,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        // A subshell, so a body that exits still reports how it went.
        var script = $$"""
            cd /workspace || exit 1
            log=$(mktemp) || exit 1
            if ( {{body}}
            ) > "$log" 2>&1
            then echo {{Succeeded}}; else echo {{Failed}}; fi
            tail -c 3000 "$log"
            rm -f "$log"
            """;
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", script, "sh", .. arguments],
            MaximumOutputBytes,
            Timeout,
            cancellationToken);
        if (output is null)
        {
            return null;
        }

        var parts = output.Split('\n', 2);
        return parts is [Succeeded or Failed, _]
            ? new GitResult(parts[0] == Succeeded, parts[1].Trim())
            : throw new InvalidOperationException("The git command in the session could not be run.");
    }
}
