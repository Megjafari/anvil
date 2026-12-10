namespace Anvil.Api.Runner;

// Paths in neither list were committed in the session.
public sealed record RunnerDiff(string Patch, bool IsTruncated, IReadOnlyList<string> StagedPaths, IReadOnlyList<string> UnstagedPaths);
