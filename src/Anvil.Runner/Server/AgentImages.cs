using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Server;

// IsBehind: a running session runs an older build than the tag now points to, so the server should pull it.
// RunningDigests is empty when no running session uses the image, and then the server's copy cannot be told.
public sealed record AgentImageStatus(string Image, string? LatestDigest, IReadOnlyList<string> RunningDigests, bool IsBehind);

public sealed class AgentImageCheck(
    ISessionRuntime runtime,
    RegistryDigests registry,
    IOptions<SessionContainerOptions> options,
    ILogger<AgentImageCheck> logger)
{
    public async Task<IReadOnlyList<AgentImageStatus>> CheckAsync(CancellationToken cancellationToken)
    {
        var running = (await runtime.ListAsync(cancellationToken))
            .Where(session => session is { State: SessionState.Running, ImageDigest: not null })
            .Select(session => session.ImageDigest!)
            .ToList();
        var images = new[] { options.Value.Image, options.Value.ToolchainImages.DotNet, options.Value.ToolchainImages.Node, options.Value.ToolchainImages.Full }
            .Where(image => !string.IsNullOrWhiteSpace(image))
            .Select(image => image!)
            .Distinct();

        return await Task.WhenAll(images.Select(image => CheckAsync(image, running, cancellationToken)));
    }

    private async Task<AgentImageStatus> CheckAsync(string image, IReadOnlyList<string> running, CancellationToken cancellationToken)
    {
        var reference = ImageReference.Parse(image);
        var digests = reference is null
            ? []
            : running.Where(digest => digest.StartsWith($"{reference.Name}@", StringComparison.Ordinal))
                .Select(digest => digest[(reference.Name.Length + 1)..])
                .Distinct()
                .ToList();
        string? latest = null;
        if (reference is not null)
        {
            try
            {
                latest = await registry.LatestAsync(reference, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not ask the registry about {Image}", image);
            }
        }

        return new AgentImageStatus(image, latest, digests, latest is not null && digests.Any(digest => digest != latest));
    }
}
