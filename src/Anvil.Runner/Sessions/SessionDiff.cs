namespace Anvil.Runner.Sessions;

// Paths in neither list were committed in the session. Commits are the session's own, newest first.
public sealed record SessionDiff(
    string Patch,
    bool IsTruncated,
    IReadOnlyList<string> StagedPaths,
    IReadOnlyList<string> UnstagedPaths,
    IReadOnlyList<SessionCommit> Commits);

public sealed record SessionCommit(string Hash, string Subject);
