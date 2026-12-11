namespace Anvil.Api.Runner;

// Without an id another run is still going.
public sealed record RunnerStartedRun(string? Id);

// State is Running, Finished or Interrupted.
public sealed record RunnerRun(
    string Id,
    string Name,
    string Command,
    string State,
    int? ExitCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record RunnerRunOutput(RunnerRun Run, string Output, bool IsTruncated);
