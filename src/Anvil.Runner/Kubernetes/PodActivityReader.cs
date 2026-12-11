using System.Globalization;
using System.Net.WebSockets;
using Anvil.Runner.Sessions;
using k8s.Autorest;

namespace Anvil.Runner.Kubernetes;

public sealed class PodActivityReader(PodCommand command, ILogger<PodActivityReader> logger)
{
    private static readonly string ReadLimit = (ActivityReport.MaximumBytes + 1).ToString(CultureInfo.InvariantCulture);

    public async Task<(SessionActivity? Activity, string? Title)> ReadAsync(string podName, CancellationToken cancellationToken)
    {
        try
        {
            var report = await command.ReadOutputAsync(
                podName,
                ["head", "-c", ReadLimit, ActivityReport.Path],
                ActivityReport.MaximumBytes,
                cancellationToken);
            return report is null ? (null, null) : ActivityReport.Parse(report);
        }
        catch (Exception exception) when (exception is HttpOperationException or WebSocketException or TimeoutException)
        {
            logger.LogWarning(exception, "Could not read the activity of {Pod}", podName);
            return (null, null);
        }
    }
}
