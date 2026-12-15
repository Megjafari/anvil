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
        MirrorVolume = $"anvil-mirrors-test-{Id}";
        var options = Microsoft.Extensions.Options.Options.Create(new SessionContainerOptions
        {
            Image = Image,
            Network = Network,
            MirrorVolume = MirrorVolume,
            MemoryBytes = 1024L * 1024 * 1024,
            Cpus = 1,
            PidsLimit = 256,
            TmpSizeBytes = 64L * 1024 * 1024,
            GitName = "Anvil Test",
            GitEmail = "test@example.com",
        });
        AgentNetwork = new AgentNetwork(Docker, options, NullLogger<AgentNetwork>.Instance);
        var specification = new SessionContainerSpecification(options);
        Checkout = new WorkspaceCheckout(Docker, specification, NullLogger<WorkspaceCheckout>.Instance);
        Runtime = new DockerSessionRuntime(
            Docker,
            specification,
            AgentNetwork,
            new AgentImages(Docker, NullLogger<AgentImages>.Instance),
            Checkout,
            new SessionActivityReader(Docker));
        Terminals = new DockerTerminalAttacher(Docker, NullLogger<DockerTerminalAttacher>.Instance);
        Ports = new DockerSessionPorts(Docker);
    }

    public SessionId Id { get; } = SessionId.From(Guid.NewGuid());

    public string Image { get; } = Environment.GetEnvironmentVariable(ImageVariable) ?? "anvil-agent:dev";

    public string Network { get; }

    public string MirrorVolume { get; }

    public static RepositoryUrl PublicRepository { get; } = Repository("https://github.com/octocat/Hello-World.git");

    public IDockerClient Docker { get; } = new DockerClientBuilder().Build();

    public DockerSessionRuntime Runtime { get; }

    public DockerTerminalAttacher Terminals { get; }

    public DockerSessionPorts Ports { get; }

    private AgentNetwork AgentNetwork { get; }

    private WorkspaceCheckout Checkout { get; }

    public static RepositoryUrl Repository(string text) =>
        RepositoryUrl.TryParse(text, out var url) ? url : throw new ArgumentException(text, nameof(text));

    public Task<Session> StartAsync() => Runtime.StartAsync(Id, PublicRepository, Image, SessionLimits.Default, CancellationToken.None);

    public async Task<int> CheckoutContainerCountAsync()
    {
        var containers = await Docker.Containers.ListContainersAsync(
            new ContainersListParameters { All = true, Filters = SessionResources.CheckoutFilter(Id) },
            CancellationToken.None);
        return containers.Count;
    }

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
            SessionNaming.SessionName(Id),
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

    private async Task DeleteMirrorVolumeIfCreatedAsync()
    {
        var volumes = await Docker.Volumes.ListAsync(
            new VolumesListParameters
            {
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["name"] = new Dictionary<string, bool> { [MirrorVolume] = true },
                },
            },
            CancellationToken.None);

        foreach (var volume in volumes.Volumes ?? [])
        {
            await Docker.Volumes.RemoveAsync(volume.Name, force: true, CancellationToken.None);
        }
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
        await DeleteMirrorVolumeIfCreatedAsync();
        await DeleteNetworkIfCreatedAsync();
        Checkout.Dispose();
        AgentNetwork.Dispose();
        Docker.Dispose();
    }
}
