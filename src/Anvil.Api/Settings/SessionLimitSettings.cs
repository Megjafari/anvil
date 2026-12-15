namespace Anvil.Api.Settings;

// What one session may use, chosen in the app. A null field keeps the runner's own setting.
public sealed record SessionLimitSettings(double? Cpus, long? MemoryBytes, long? DockerMemoryBytes, long? DockerStorageBytes)
{
    public const string Key = "session-limits";

    public static readonly SessionLimitSettings RunnerDefaults = new(null, null, null, null);
}
