using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Tests.Docker;

public sealed class DockerSessionRuntimeTests : IAsyncLifetime
{
    private const string EnabledVariable = "ANVIL_DOCKER_TESTS";
    private const string ImageVariable = "ANVIL_AGENT_IMAGE";
    private const string TestNetwork = "anvil-agents-test";

    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private readonly SessionId _id = SessionId.From(Guid.NewGuid());
    private readonly IDockerClient _docker = new DockerClientBuilder().Build();
    private readonly DockerSessionRuntime _runtime;
    private readonly AgentNetwork _network;

    public DockerSessionRuntimeTests()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new SessionContainerOptions
        {
            Image = Environment.GetEnvironmentVariable(ImageVariable) ?? "anvil-agent:dev",
            Network = TestNetwork,
            MemoryBytes = 1024L * 1024 * 1024,
            Cpus = 1,
            PidsLimit = 256,
            TmpSizeBytes = 64L * 1024 * 1024,
        });
        _network = new AgentNetwork(_docker, options);
        _runtime = new DockerSessionRuntime(_docker, new SessionContainerSpecification(options), _network);
    }

    public ValueTask InitializeAsync()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable(EnabledVariable) == "1",
            $"Set {EnabledVariable}=1 to run tests against the local Docker engine.");
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (Environment.GetEnvironmentVariable(EnabledVariable) == "1")
        {
            await _runtime.DeleteAsync(_id, CancellationToken.None);
            await _docker.Networks.DeleteNetworkAsync(TestNetwork, CancellationToken.None);
        }

        _network.Dispose();
        _docker.Dispose();
    }

    [Fact]
    public async Task Session_StartsListsStopsAndDeletesItsResources()
    {
        var started = await _runtime.StartAsync(_id, Cancellation);
        var listed = await _runtime.ListAsync(Cancellation);
        var inspected = await _docker.Containers.InspectContainerAsync($"anvil-session-{_id}", Cancellation);

        Assert.Equal(SessionState.Running, started.State);
        Assert.Contains(listed, session => session.Id == _id);
        Assert.True(inspected.HostConfig?.ReadonlyRootfs);
        Assert.Equal(TestNetwork, inspected.HostConfig?.NetworkMode);

        Assert.True(await _runtime.StopAsync(_id, Cancellation));
        Assert.Null(await _runtime.FindAsync(_id, Cancellation));
        Assert.Equal(2, await SessionVolumeCountAsync());

        Assert.True(await _runtime.DeleteAsync(_id, Cancellation));
        Assert.Equal(0, await SessionVolumeCountAsync());
    }

    [Fact]
    public async Task StartAsync_IsIdempotent()
    {
        var first = await _runtime.StartAsync(_id, Cancellation);
        var second = await _runtime.StartAsync(_id, Cancellation);

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await _runtime.ListAsync(Cancellation), session => session.Id == _id);
    }

    private async Task<int> SessionVolumeCountAsync()
    {
        var volumes = await _docker.Volumes.ListAsync(
            new VolumesListParameters
            {
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["label"] = new Dictionary<string, bool> { [$"anvil.session={_id}"] = true },
                },
            },
            Cancellation);
        return volumes.Volumes?.Count ?? 0;
    }
}
