using Docker.DotNet;
using Anvil.Runner.Sessions;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

// Pulls a session's image the first time it is needed, so a server does not have to fetch every toolchain up front.
public sealed class AgentImages(IDockerClient docker, ILogger<AgentImages> logger)
{
    public async Task EnsurePresentAsync(string image, CancellationToken cancellationToken)
    {
        try
        {
            await docker.Images.InspectImageAsync(image, cancellationToken);
            return;
        }
        catch (DockerImageNotFoundException)
        {
            logger.LogInformation("Pulling the session image {Image}", image);
        }

        try
        {
            await docker.Images.CreateImageAsync(
                new ImagesCreateParameters { FromImage = image },
                authConfig: null,
                new Progress<JSONMessage>(),
                cancellationToken);
        }
        catch (DockerApiException exception)
        {
            throw new ImageUnavailableException($"The image {image} could not be pulled: {exception.ResponseBody}", exception);
        }
    }
}
