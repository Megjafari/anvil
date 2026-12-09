namespace Anvil.Runner.Sessions;

internal static class WorkspacePush
{
    public const int MessageMaxLength = 2000;

    private const int MaximumOutputBytes = 4096;
    private const string Succeeded = "ok";
    private const string Failed = "failed";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    // The message and branch arrive as arguments, never as part of the script. Pushing to the session's own branch,
    // whatever is checked out, keeps a session from ever pushing to the default branch.
    private static readonly string Script = $$"""
        cd /workspace || exit 1
        log=$(mktemp) || exit 1
        if { git add --all && { git diff --cached --quiet || git commit --quiet --message "$1"; } \
          && git push --quiet origin "HEAD:refs/heads/$2"; } > "$log" 2>&1
        then echo {{Succeeded}}; else echo {{Failed}}; fi
        tail -c 3000 "$log"
        rm -f "$log"
        """;

    public static async Task<PushResult?> CommitAndPushAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string message,
        CancellationToken cancellationToken)
    {
        var branch = SessionNaming.BranchName(id);
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", Script, "sh", message, branch],
            MaximumOutputBytes,
            Timeout,
            cancellationToken);
        if (output is null)
        {
            return null;
        }

        var parts = output.Split('\n', 2);
        return parts is [Succeeded or Failed, _]
            ? new PushResult(parts[0] == Succeeded, branch, parts[1].Trim())
            : throw new InvalidOperationException("The session's changes could not be pushed.");
    }
}
