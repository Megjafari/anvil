using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Access;
using Anvil.Api.Live;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Access;

public sealed class RestrictedAccessTests(RestrictedApiFactory factory) : IClassFixture<RestrictedApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private HttpClient ClientFor(string? login)
    {
        var http = factory.CreateClient();
        if (login is not null)
        {
            http.DefaultRequestHeaders.Add(TailscaleAuthentication.LoginHeader, login);
        }

        return http;
    }

    [Fact]
    public async Task Api_RefusesRequestsWithoutATailscaleLogin()
    {
        var response = await ClientFor(null).GetAsync("/api/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Api_RefusesLoginsThatAreNotAllowed()
    {
        var response = await ClientFor("someone@example.com").GetAsync("/api/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(RestrictedApiFactory.Owner)]
    [InlineData("MEG@example.com")]
    [InlineData("second@example.com")]
    public async Task Api_AcceptsAllowedLogins(string login)
    {
        var response = await ClientFor(login).GetAsync("/api/sessions", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Me_ReturnsTheSignedInLogin()
    {
        var me = await ClientFor(RestrictedApiFactory.Owner).GetFromJsonAsync<CurrentUserResponse>("/api/me", Cancellation);

        Assert.Equal(RestrictedApiFactory.Owner, me?.Login);
    }

    [Fact]
    public async Task Writes_AreRefusedWithoutAnAllowedLogin()
    {
        var response = await ClientFor("someone@example.com").PostAsJsonAsync(
            "/api/repositories",
            new { name = "sneaky", cloneUrl = "https://github.com/example/sneaky.git" },
            Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Hub_RefusesConnectionsWithoutAnAllowedLogin()
    {
        var anonymous = await ClientFor(null).PostAsync($"{SessionHub.Path}/negotiate?negotiateVersion=1", content: null, Cancellation);
        var owner = await ClientFor(RestrictedApiFactory.Owner).PostAsync($"{SessionHub.Path}/negotiate?negotiateVersion=1", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
    }

    [Fact]
    public async Task Terminal_RefusesConnectionsWithoutAnAllowedLogin()
    {
        var socket = factory.Server.CreateWebSocketClient();

        var refused = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => socket.ConnectAsync(
            new Uri(factory.Server.BaseAddress, $"/api/sessions/{Guid.NewGuid()}/terminal?columns=80&rows=24"),
            Cancellation));

        Assert.Contains("401", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Health_StaysOpen()
    {
        var response = await ClientFor(null).GetAsync("/healthz", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
