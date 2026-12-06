using Anvil.Runner.Sessions;
using System.Net;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Docker;

public sealed class AgentNetwork(
    IDockerClient docker,
    IOptions<SessionContainerOptions> options,
    ILogger<AgentNetwork> logger) : IDisposable
{
    private readonly string _name = options.Value.Network;
    private readonly SemaphoreSlim _creation = new(1, 1);
    private bool _exists;

    public async Task EnsureExistsAsync(CancellationToken cancellationToken)
    {
        if (_exists)
        {
            return;
        }

        await _creation.WaitAsync(cancellationToken);
        try
        {
            if (!await ExistsAsync(cancellationToken))
            {
                await CreateAsync(cancellationToken);
            }

            _exists = true;
        }
        finally
        {
            _creation.Release();
        }
    }

    public void Dispose() => _creation.Dispose();

    private async Task<bool> ExistsAsync(CancellationToken cancellationToken)
    {
        var networks = await docker.Networks.ListNetworksAsync(
            new NetworksListParameters
            {
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["name"] = new Dictionary<string, bool> { [_name] = true },
                },
            },
            cancellationToken);

        return networks.Any(network => network.Name == _name);
    }

    private async Task CreateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await CreateNetworkAsync(cancellationToken);
        }
        catch (DockerApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            logger.LogInformation("Network {Network} was created by someone else in the meantime", _name);
        }
    }

    private Task CreateNetworkAsync(CancellationToken cancellationToken) =>
        docker.Networks.CreateNetworkAsync(
            new NetworksCreateParameters
            {
                Name = _name,
                Driver = "bridge",
                Labels = new Dictionary<string, string> { [SessionNaming.ManagedLabel] = "true" },
                Options = new Dictionary<string, string> { ["com.docker.network.bridge.enable_icc"] = "false" },
            },
            cancellationToken);
}
