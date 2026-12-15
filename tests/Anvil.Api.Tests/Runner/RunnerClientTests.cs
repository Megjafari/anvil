using Anvil.Api.Repositories;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Anvil.Api.Runner;
using Anvil.Api.Settings;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Tests.Runner;

public sealed class RunnerClientTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static readonly Guid SessionId = Guid.Parse("01a24152-097d-702e-922c-898b11260185");

    [Fact]
    public async Task StartSession_PutsTheCloneUrlToTheSession()
    {
        var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK));

        await Client(handler).StartSessionAsync(SessionId, "https://github.com/example/anvil.git", Toolchain.Full, "make", null, new SessionLimitSettings(2, null, null, null), Cancellation);

        Assert.Equal(HttpMethod.Put, handler.Method);
        Assert.Equal("/sessions/01a24152097d702e922c898b11260185", handler.Path);
        Assert.Equal("https://github.com/example/anvil.git", handler.Body?.GetProperty("cloneUrl").GetString());
        Assert.Equal("Full", handler.Body?.GetProperty("toolchain").GetString());
        Assert.Equal("make", handler.Body?.GetProperty("buildCommand").GetString());
        Assert.Equal(2, handler.Body?.GetProperty("limits").GetProperty("cpus").GetDouble());
    }

    [Fact]
    public async Task StartSession_TurnsAFailedCheckoutIntoItsReason()
    {
        var problem = JsonContent.Create(new { title = "The repository could not be checked out.", detail = "Could not fetch it." });
        var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity) { Content = problem });

        var failure = await Assert.ThrowsAsync<SessionStartFailedException>(
            () => Client(handler).StartSessionAsync(SessionId, "https://github.com/example/anvil.git", Toolchain.None, null, null, SessionLimitSettings.RunnerDefaults, Cancellation));

        Assert.Equal("Could not fetch it.", failure.Message);
    }

    [Fact]
    public async Task StartSession_TreatsOtherErrorsAsUnavailable()
    {
        var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => Client(handler).StartSessionAsync(SessionId, "https://github.com/example/anvil.git", Toolchain.None, null, null, SessionLimitSettings.RunnerDefaults, Cancellation));
    }

    [Fact]
    public async Task ListGitHubRepositories_ReadsTheRunnersList()
    {
        var list = JsonContent.Create(new
        {
            hasToken = true,
            repositories = new[] { new { fullName = "meg/api", cloneUrl = "https://github.com/meg/api.git", isPrivate = true, canPush = true } },
        });
        var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK) { Content = list });

        var repositories = await Client(handler).ListGitHubRepositoriesAsync(Cancellation);

        Assert.Equal("/github/repositories", handler.Path);
        Assert.True(repositories.HasToken);
        Assert.Equal("meg/api", Assert.Single(repositories.Repositories).FullName);
    }

    [Fact]
    public async Task ListGitHubRepositories_TurnsABadGatewayIntoItsReason()
    {
        var problem = JsonContent.Create(new { title = "Bad Gateway", detail = "GitHub answered 401 when listing repositories." });
        var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = problem });

        var failure = await Assert.ThrowsAsync<GitHubUnavailableException>(() => Client(handler).ListGitHubRepositoriesAsync(Cancellation));

        Assert.Equal("GitHub answered 401 when listing repositories.", failure.Message);
    }

    private static RunnerClient Client(HttpMessageHandler handler) => new(
        new HttpClient(handler) { BaseAddress = new Uri("http://runner.test") },
        Options.Create(new RunnerOptions { BaseUrl = "http://runner.test", ApiKey = new string('k', 32) }));

    private sealed class RecordingHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }

        public string? Path { get; private set; }

        public JsonElement? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri?.AbsolutePath;
            if (request.Content is not null)
            {
                Body = await request.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            }

            return response;
        }
    }
}
