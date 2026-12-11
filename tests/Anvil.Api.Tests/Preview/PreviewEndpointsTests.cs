using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Preview;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Preview;

public sealed class PreviewEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Show_PointsThePreviewAtOnePortOfARunningSession()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var first = await _api.StartSessionAsync(repository.Id);
        var second = await _api.StartSessionAsync(repository.Id);

        await _api.Http.PutAsJsonAsync($"/api/sessions/{first.Id}/preview", new { port = 3000 }, Cancellation);
        var shown = await _api.Http.PutAsJsonAsync($"/api/sessions/{second.Id}/preview", new { port = 5173 }, Cancellation);
        var current = await _api.Http.GetFromJsonAsync<PreviewResponse>("/api/preview", Cancellation);
        var closed = await _api.Http.DeleteAsync("/api/preview", Cancellation);
        var afterClose = await _api.Http.GetFromJsonAsync<PreviewResponse>("/api/preview", Cancellation);

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.Equal((second.Id, 5173), (current?.SessionId, current?.Port));
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);
        Assert.Equal((null, null), (afterClose?.SessionId, afterClose?.Port));
    }

    [Fact]
    public async Task Show_RefusesBadPortsAndSessionsThatDoNotRun()
    {
        var repository = await _api.RegisterRepositoryAsync();
        var session = await _api.StartSessionAsync(repository.Id);
        var path = $"/api/sessions/{session.Id}/preview";

        var noPort = await _api.Http.PutAsJsonAsync(path, new { }, Cancellation);
        var tooHigh = await _api.Http.PutAsJsonAsync(path, new { port = 70000 }, Cancellation);
        var unknown = await _api.Http.PutAsJsonAsync($"/api/sessions/{Guid.NewGuid()}/preview", new { port = 3000 }, Cancellation);
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.PutAsJsonAsync(path, new { port = 3000 }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, noPort.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
    }
}
