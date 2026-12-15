namespace Anvil.Runner.Sessions;

// Limits chosen in the app for one session. A null field keeps the runner's own setting for it.
public sealed record SessionLimits(double? Cpus = null, long? MemoryBytes = null, long? DockerMemoryBytes = null, long? DockerStorageBytes = null)
{
    public const double MinimumCpus = 0.25;
    public const long MinimumMemoryBytes = 512L * 1024 * 1024;
    public const long MinimumStorageBytes = 1024L * 1024 * 1024;

    public static readonly SessionLimits Default = new();

    public bool IsValid =>
        Cpus is null or >= MinimumCpus
        && MemoryBytes is null or >= MinimumMemoryBytes
        && DockerMemoryBytes is null or >= MinimumMemoryBytes
        && DockerStorageBytes is null or >= MinimumStorageBytes;
}
