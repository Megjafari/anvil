using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
using Anvil.Api.Settings;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Settings;

public sealed class SessionLimitSettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const long Gib = 1024L * 1024 * 1024;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    private void ServerOf(int cpus, long memoryGib) =>
        factory.Runner.Server = new RunnerServer(cpus, 0, memoryGib * Gib, memoryGib * Gib, 500 * Gib, 400 * Gib, []);

    [Fact]
    public async Task Limits_AreSavedAndNewSessionsStartWithThem()
    {
        ServerOf(cpus: 8, memoryGib: 16);
        var limits = new SessionLimitSettings(Cpus: 2, MemoryBytes: 4 * Gib, DockerMemoryBytes: 2 * Gib, DockerStorageBytes: 20 * Gib);

        var saved = await _api.Http.PutAsJsonAsync("/api/settings/sessions", limits, Cancellation);
        var read = await _api.Http.GetFromJsonAsync<SessionLimitSettings>("/api/settings/sessions", Cancellation);
        var repository = await _api.RegisterRepositoryAsync("limits");
        var session = await _api.StartSessionAsync(repository.Id);
        await _api.WaitUntilStartedAsync(session.Id);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(limits, read);
        Assert.Equal(limits, factory.Runner.Limits[session.Id]);
    }

    [Theory]
    [InlineData(9.0, null)]
    [InlineData(0.1, null)]
    [InlineData(null, 17L)]
    public async Task Limits_MustFitOnTheServer(double? cpus, long? memoryGib)
    {
        ServerOf(cpus: 8, memoryGib: 16);

        var response = await _api.Http.PutAsJsonAsync(
            "/api/settings/sessions",
            new SessionLimitSettings(cpus, memoryGib * Gib, null, null),
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
