using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;

namespace Anvil.Runner.Tests.Api;

public sealed class SessionEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private static readonly StartSessionRequest Repository = new("https://github.com/example/anvil.git");

    private HttpClient AuthorizedClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        return client;
    }

    [Fact]
    public async Task Sessions_RejectRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sessions_RejectRequestsWithWrongApiKey()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, "wrong-key");

        var response = await client.GetAsync("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Healthz_IsAvailableWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/healthz", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StartSession_ReturnsRunningSessionThatShowsUpInList()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");

        var started = await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);
        var session = await started.Content.ReadFromJsonAsync<SessionResponse>(Cancellation);
        var sessions = await client.GetFromJsonAsync<List<SessionResponse>>("/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(id, session?.Id);
        Assert.Equal("Running", session?.State);
        Assert.Contains(sessions ?? [], listed => listed.Id == id);
    }

    [Fact]
    public async Task StopSession_RemovesItAndReturnsNotFoundAfterwards()
    {
        var client = AuthorizedClient();
        var id = Guid.NewGuid().ToString("N");
        await client.PutAsJsonAsync($"/sessions/{id}", Repository, Cancellation);

        var stopped = await client.PostAsync($"/sessions/{id}/stop", content: null, Cancellation);
        var stoppedAgain = await client.PostAsync($"/sessions/{id}/stop", content: null, Cancellation);
        var lookup = await client.GetAsync($"/sessions/{id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, stoppedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000000000000000000000000000")]
    public async Task Sessions_RejectInvalidIds(string id)
    {
        var response = await AuthorizedClient().GetAsync($"/sessions/{id}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
