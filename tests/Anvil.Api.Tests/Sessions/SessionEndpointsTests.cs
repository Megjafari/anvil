using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Sessions;

public sealed class SessionEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Start_RunsSessionOnRunnerAndStoresIt()
    {
        var repository = await _api.RegisterRepositoryAsync();

        var session = await _api.StartSessionAsync(repository.Id);
        var stored = await ApiClient.ReadAsync<SessionResponse>(await _api.Http.GetAsync($"/api/sessions/{session.Id}", Cancellation));

        Assert.Equal(SessionState.Running, session.State);
        Assert.Equal(repository.Id, stored.RepositoryId);
        Assert.Contains(("start", session.Id), factory.Runner.Calls);
        Assert.Equal(repository.CloneUrl, factory.Runner.CloneUrls[session.Id]);
    }

    [Fact]
    public async Task Start_RejectsUnknownRepository()
    {
        var response = await _api.Http.PostAsJsonAsync("/api/sessions", new StartSessionRequest(Guid.NewGuid()), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Stop_ThenStart_RestartsTheSameSession()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);

        var stopped = await _api.PostSessionAsync(session.Id, "stop");
        await _api.PostSessionAsync(session.Id, "start");
        var restarted = await _api.WaitUntilStartedAsync(session.Id);

        Assert.Equal(SessionState.Stopped, stopped.State);
        Assert.NotNull(stopped.EndedAt);
        Assert.Equal(SessionState.Running, restarted.State);
        Assert.Equal(session.Id, restarted.Id);
        Assert.Contains(("stop", session.Id), factory.Runner.Calls);
        Assert.Equal(2, factory.Runner.Calls.Count(call => call == ("start", session.Id)));
    }

    [Fact]
    public async Task Delete_RemovesSessionFromRunnerAndDatabase()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);

        var deleted = await _api.Http.DeleteAsync($"/api/sessions/{session.Id}", Cancellation);
        var lookup = await _api.Http.GetAsync($"/api/sessions/{session.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
        Assert.Contains(("delete", session.Id), factory.Runner.Calls);
    }

    [Fact]
    public async Task Start_MarksSessionFailedWhenRunnerIsUnavailable()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.FailStarts = true;
        try
        {
            var session = await _api.StartSessionAsync(repository.Id);

            Assert.Equal(SessionState.Failed, session.State);
            Assert.NotNull(session.FailureReason);
        }
        finally
        {
            factory.Runner.FailStarts = false;
        }
    }

    [Fact]
    public async Task Start_RecordsWhyTheCheckoutFailed()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.CheckoutFailure = "Could not fetch the repository.";
        try
        {
            var session = await _api.StartSessionAsync(repository.Id);

            Assert.Equal(SessionState.Failed, session.State);
            Assert.Equal("Could not fetch the repository.", session.FailureReason);
        }
        finally
        {
            factory.Runner.CheckoutFailure = null;
        }
    }
}
