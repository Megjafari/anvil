namespace Anvil.Api.Runner;

public sealed record RunnerServer(
    int CpuCount,
    double LoadAverage,
    long MemoryTotalBytes,
    long MemoryAvailableBytes,
    long DiskTotalBytes,
    long DiskFreeBytes,
    IReadOnlyList<RunnerSessionUsage> Sessions);

// CPU is the share of one core, so two busy cores make 200.
public sealed record RunnerSessionUsage(Guid Id, double CpuPercent, long MemoryBytes);
