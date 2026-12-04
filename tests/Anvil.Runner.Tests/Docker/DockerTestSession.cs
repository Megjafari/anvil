using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anvil.Runner.Tests.Docker;

internal sealed class DockerTestSession : IAsyncDisposable
{
    private const string EnabledVariable = "ANVIL_DOCKER_TESTS";
    private const string ImageVariable = "ANVIL_AGENT_IMAGE";

    private DockerTestSession()
    {
        Network = $"anvil-agents-test-{Id}";
        var options = Microsoft.Extensions.Options.Options.Create(new SessionContainerOptions
        {
            Image = Environment.GetEnvironmentVariable(ImageVariable) ?? "anvil-agent:dev",
            Network = Network,
            MemoryBytes = 1024L * 1024 * 1024,
            Cpus = 1,
            PidsLimit = 256,
            TmpSizeBytes = 64L * 1024 * 1024,
        });
        AgentNetwork = new AgentNetwork(Docker, options, NullLogger<AgentNetwork>.Instance);
        Runtime = new DockerSessionRuntime(Docker, new SessionContainerSpecification(options), AgentNetwork);
        Terminals = new DockerTerminalAttacher(Docker, NullLogger<DockerTerminalAttacher>.Instance);
    }

    public SessionId Id { get; } = SessionId.From(Guid.NewGuid());

    public string Network { get; }

    public IDockerClient Docker { get; } = new DockerClientBuilder().Build();

    public DockerSessionRuntime Runtime { get; }

    public DockerTerminalAttacher Terminals { get; }

    private AgentNetwork AgentNetwork { get; }

    public static DockerTestSession CreateOrSkip()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable(EnabledVariable) == "1",
            $"Set {EnabledVariable}=1 to run tests against the local Docker engine.");
        return new DockerTestSession();
    }

    public async Task<string> ExecuteAsync(params string[] command)
    {
        var exec = await Docker.Exec.CreateContainerExecAsync(
            SessionResources.ContainerName(Id),
            new ContainerExecCreateParameters { Cmd = command, AttachStdout = true, AttachStderr = true },
            CancellationToken.None);
        using var stream = await Docker.Exec.StartContainerExecAsync(
            exec.ID,
            new ContainerExecStartParameters(),
            CancellationToken.None);
        var (stdout, _) = await stream.ReadOutputToEndAsync(CancellationToken.None);
        return stdout;
    }

    public async Task<int> VolumeCountAsync()
    {
        var volumes = await Docker.Volumes.ListAsync(
            new VolumesListParameters { Filters = SessionResources.SessionFilter(Id) },
            CancellationToken.None);
        return volumes.Volumes?.Count ?? 0;
    }

    private async Task DeleteNetworkIfCreatedAsync()
    {
        try
        {
            await Docker.Networks.DeleteNetworkAsync(Network, CancellationToken.None);
        }
        catch (DockerNetworkNotFoundException)
        {
            Assert.Equal(0, await VolumeCountAsync());
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Runtime.DeleteAsync(Id, CancellationToken.None);
        await DeleteNetworkIfCreatedAsync();
        AgentNetwork.Dispose();
        Docker.Dispose();
    }
}
