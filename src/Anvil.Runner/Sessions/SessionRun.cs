using System.Text.Json.Serialization;

namespace Anvil.Runner.Sessions;

[JsonConverter(typeof(JsonStringEnumConverter<RunState>))]
public enum RunState
{
    Running,
    Finished,

    // Stopped by the user, or cut off when the session stopped.
    Interrupted,
}

public sealed record SessionRun(
    string Id,
    string Name,
    string Command,
    RunState State,
    int? ExitCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);

// The end of what the run wrote, both streams together.
public sealed record RunOutput(SessionRun Run, string Output, bool IsTruncated);
