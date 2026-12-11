namespace Anvil.Api.Runner;

public sealed record RunnerCheckpoint(string Id, string Label, DateTimeOffset CreatedAt);

public sealed record RunnerCreatedCheckpoint(string Id);

// Status is git's letter: A, M, D or T, for what restoring does to the file.
public sealed record RunnerCheckpointFile(string Status, string Path);

public sealed record RunnerCheckpointChanges(int CommitsSince, IReadOnlyList<RunnerCheckpointFile> Files);

// The session's image has no checkpoints yet.
public sealed class CheckpointsUnavailableException(string message) : Exception(message);
