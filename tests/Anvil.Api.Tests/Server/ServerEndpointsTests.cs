using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
using Anvil.Api.Server;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Server;

public sealed class ServerEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Get_PassesOnTheRunnersFiguresOrSaysItCannotReachIt()
    {
        factory.Runner.Server = null;
        var unreachable = await _api.Http.GetAsync("/api/server", Cancellation);

        var sessionId = Guid.CreateVersion7();
        factory.Runner.Server = new RunnerServer(8, 1.5, 16_000_000_000, 9_000_000_000, 500_000_000_000, 200_000_000_000, [new RunnerSessionUsage(sessionId, 42.5, 524_288_000)]);
        var server = await _api.Http.GetFromJsonAsync<RunnerServer>("/api/server", Cancellation);

        Assert.Equal(HttpStatusCode.BadGateway, unreachable.StatusCode);
        Assert.Equal(8, server?.CpuCount);
        Assert.Equal(new RunnerSessionUsage(sessionId, 42.5, 524_288_000), Assert.Single(server?.Sessions ?? []));
    }

    [Fact]
    public async Task Containers_SayWhichSessionsAnvilKnowsAndRemoveOnlyTheOthers()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var orphan = Guid.CreateVersion7();
        factory.Runner.Containers[orphan] = new RunnerSession(orphan.ToString("N"), "Stopped", null, CreatedAt: DateTimeOffset.UnixEpoch);

        var containers = await _api.Http.GetFromJsonAsync<List<ContainerResponse>>("/api/server/containers", Cancellation);
        var refused = await _api.Http.DeleteAsync($"/api/server/containers/{session.Id}", Cancellation);
        var removed = await _api.Http.DeleteAsync($"/api/server/containers/{orphan}", Cancellation);

        Assert.True(containers?.Single(container => container.SessionId == session.Id).IsKnown);
        Assert.Equal(new ContainerResponse(orphan, "Stopped", DateTimeOffset.UnixEpoch, false), containers?.Single(container => container.SessionId == orphan));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Contains(("delete", orphan), factory.Runner.Calls);
        Assert.DoesNotContain(("delete", session.Id), factory.Runner.Calls);
    }

    [Fact]
    public async Task Cluster_IsNullWithDockerAndPassedOnWithKubernetes()
    {
        factory.Runner.Cluster = null;
        var docker = await _api.Http.GetFromJsonAsync<ClusterResponse>("/api/cluster", Cancellation);
        factory.Runner.Cluster = new RunnerCluster(true, [new RunnerArgoCdApplication("argocd", "anvil", "default", "OutOfSync", "Degraded")], []);
        var kubernetes = await _api.Http.GetFromJsonAsync<ClusterResponse>("/api/cluster", Cancellation);
        factory.Runner.FailCluster = true;
        var failed = await _api.Http.GetAsync("/api/cluster", Cancellation);
        factory.Runner.FailCluster = false;
        factory.Runner.Cluster = null;

        Assert.Null(docker?.Cluster);
        Assert.Equal("Degraded", Assert.Single(kubernetes?.Cluster?.Applications ?? []).Health);
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
    }
}
