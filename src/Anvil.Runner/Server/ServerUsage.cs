using System.Globalization;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Server;

public sealed record ServerUsage(
    int CpuCount,
    double LoadAverage,
    long MemoryTotalBytes,
    long MemoryAvailableBytes,
    long DiskTotalBytes,
    long DiskFreeBytes,
    IReadOnlyList<SessionUsage> Sessions);

// CPU is the share of one core over a second, as docker stats shows it: two busy cores make 200.
public sealed record SessionUsage(Guid Id, double CpuPercent, long MemoryBytes);

internal static class ServerUsageReader
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // The session's own cgroup (v2), sampled a second apart. Prints the CPU microseconds used in that second, then memory.
    private const string SessionScript = """
        set -e
        cd /sys/fs/cgroup
        before=$(sed -n 's/^usage_usec //p' cpu.stat)
        sleep 1
        after=$(sed -n 's/^usage_usec //p' cpu.stat)
        echo "$((after - before)) $(cat memory.current)"
        """;

    // The runner's container shares the host's /proc/loadavg and /proc/meminfo, so these are the server's figures.
    // shortcut: the disk is the one the runner's own root is on, which is where Docker keeps the session volumes on a
    // single-disk server; read a configured path if the volumes ever live on another disk.
    public static async Task<ServerUsage> ReadAsync(ISessionRuntime runtime, CancellationToken cancellationToken)
    {
        var sessions = await runtime.ListAsync(cancellationToken);
        var usage = await Task.WhenAll(sessions
            .Where(session => session.State == SessionState.Running)
            .Select(session => ReadSessionAsync(runtime, session.Id, cancellationToken)));
        var (total, available) = ParseMemory(await File.ReadAllTextAsync("/proc/meminfo", cancellationToken));
        var disk = new DriveInfo("/");

        return new ServerUsage(
            Environment.ProcessorCount,
            ParseLoad(await File.ReadAllTextAsync("/proc/loadavg", cancellationToken)),
            total,
            available,
            disk.TotalSize,
            disk.AvailableFreeSpace,
            [.. usage.OfType<SessionUsage>()]);
    }

    public static (long TotalBytes, long AvailableBytes) ParseMemory(string meminfo)
    {
        var kilobytes = meminfo.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 2)
            .ToDictionary(parts => parts[0].TrimEnd(':'), parts => long.Parse(parts[1], CultureInfo.InvariantCulture));
        return (kilobytes["MemTotal"] * 1024, kilobytes["MemAvailable"] * 1024);
    }

    public static double ParseLoad(string loadavg) =>
        double.Parse(loadavg.Split(' ')[0], CultureInfo.InvariantCulture);

    // Null when the session has no cgroup v2 figures to read.
    public static SessionUsage? ParseSession(SessionId id, string? output) =>
        output?.Trim().Split(' ') is [var cpu, var memory]
            && long.TryParse(cpu, CultureInfo.InvariantCulture, out var microseconds)
            && long.TryParse(memory, CultureInfo.InvariantCulture, out var bytes)
                ? new SessionUsage(id.Value, Math.Round(microseconds / 10_000.0, 1), bytes)
                : null;

    private static async Task<SessionUsage?> ReadSessionAsync(ISessionRuntime runtime, SessionId id, CancellationToken cancellationToken) =>
        ParseSession(id, await runtime.ReadCommandOutputAsync(id, ["sh", "-c", SessionScript], 256, Timeout, cancellationToken));
}
