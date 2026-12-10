namespace Anvil.Runner.Sessions;

// Paths in neither list were committed in the session.
public sealed record SessionDiff(
    string Patch,
    bool IsTruncated,
    IReadOnlyList<string> StagedPaths,
    IReadOnlyList<string> UnstagedPaths);
