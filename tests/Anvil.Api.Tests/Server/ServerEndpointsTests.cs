using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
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
}
