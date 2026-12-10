namespace Anvil.Api.Runner;

// Paths in neither list were committed in the session. Commits are the session's own, newest first.
public sealed record RunnerDiff(
    string Patch,
    bool IsTruncated,
    IReadOnlyList<string> StagedPaths,
    IReadOnlyList<string> UnstagedPaths,
    IReadOnlyList<RunnerCommit> Commits);

public sealed record RunnerCommit(string Hash, string Subject);
