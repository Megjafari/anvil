using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Reviews;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Reviews;

public sealed class ReviewEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Send_GivesClaudeTheDraftsAndOverallTextAsOneMessageAndKeepsThem()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        var path = $"/api/sessions/{session.Id}/review";
        await _api.Http.PostAsJsonAsync($"{path}/comments", new { text = "Simplify it.", path = "src/App.tsx", line = 42, code = "const x = 1;" }, Cancellation);
        var dropped = await ApiClient.ReadAsync<ReviewCommentResponse>(
            await _api.Http.PostAsJsonAsync($"{path}/comments", new { text = "Never mind", path = "a.txt" }, Cancellation));
        var removed = await _api.Http.DeleteAsync($"{path}/comments/{dropped.Id}", Cancellation);

        var sent = await _api.Http.PostAsJsonAsync($"{path}/send", new { text = "Add tests too." }, Cancellation);
        var comments = await ApiClient.ReadAsync<List<ReviewCommentResponse>>(sent);
        var afterSend = await _api.Http.DeleteAsync($"{path}/comments/{comments[0].Id}", Cancellation);
        var nothingLeft = await _api.Http.PostAsJsonAsync($"{path}/send", new { }, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(["Simplify it.", "Add tests too."], comments.Select(comment => comment.Text));
        Assert.All(comments, comment => Assert.NotNull(comment.SentAt));
        var message = Assert.Single(factory.Runner.Inputs, input => input.SessionId == session.Id).Text;
        Assert.Contains("1. src/App.tsx, line 42: `const x = 1;`\n   Simplify it.", message, StringComparison.Ordinal);
        Assert.Contains("Overall:\nAdd tests too.", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Never mind", message, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, afterSend.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nothingLeft.StatusCode);
    }

    [Fact]
    public async Task Comments_AreValidatedAndOnlySentToARunningSession()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        var path = $"/api/sessions/{session.Id}/review";

        var empty = await _api.Http.PostAsJsonAsync($"{path}/comments", new { text = " " }, Cancellation);
        var badLine = await _api.Http.PostAsJsonAsync($"{path}/comments", new { text = "x", path = "a.txt", line = 0 }, Cancellation);
        var unknown = await _api.Http.PostAsJsonAsync($"/api/sessions/{Guid.NewGuid()}/review/comments", new { text = "x" }, Cancellation);
        await _api.Http.PostAsJsonAsync($"{path}/comments", new { text = "Later" }, Cancellation);
        await _api.PostSessionAsync(session.Id, "stop");
        var stopped = await _api.Http.PostAsJsonAsync($"{path}/send", new { }, Cancellation);
        var kept = await _api.Http.GetFromJsonAsync<List<ReviewCommentResponse>>(path, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badLine.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
        Assert.Null(Assert.Single(kept ?? []).SentAt);
    }
}
