using System.Net;
using System.Net.WebSockets;
using Anvil.Api.Access;
using Anvil.Api.Live;
using Anvil.Api.Tests.Infrastructure;
using Anvil.Api.Tests.Terminal;
using Microsoft.AspNetCore.Http;

namespace Anvil.Api.Tests.Access;

public sealed class OtherSitesTests
{
    [Theory]
    [InlineData("same-origin", "https://anvil.example.ts.net", true)]
    [InlineData("none", null, true)]
    [InlineData("cross-site", "https://evil.example", false)]
    [InlineData("cross-site", null, false)]
    [InlineData("same-site", "https://anvil.example.ts.net:8443", false)]
    [InlineData(null, null, true)]
    [InlineData(null, "https://anvil.example.ts.net", true)]
    [InlineData(null, "https://anvil.example.ts.net:8443", false)]
    [InlineData(null, "https://evil.example", false)]
    [InlineData(null, "null", false)]
    public void IsAllowed_OnlyForAnvilsOwnPagesAndRequestsThatAreNotFromAPage(string? fetchSite, string? origin, bool expected) =>
        Assert.Equal(expected, OtherSites.IsAllowed(fetchSite, origin, new HostString("anvil.example.ts.net")));

    [Fact]
    public void IsAllowed_ComparesThePortWhenThereIsOne()
    {
        var host = new HostString("127.0.0.1", 8080);

        Assert.True(OtherSites.IsAllowed(null, "http://127.0.0.1:8080", host));
        Assert.False(OtherSites.IsAllowed(null, "http://127.0.0.1:3000", host));
    }
}

public sealed class OtherSitesRequestTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/sessions")]
    [InlineData(SessionHub.Path + "/negotiate")]
    public async Task Requests_FromAnotherSiteAreRefused(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Origin", "https://evil.example");

        var response = await factory.CreateClient().SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Terminal_IsRefusedForAnotherSiteAndOpenToAnvilItself()
    {
        var api = new ApiClient(factory.CreateClient());
        var session = await api.StartSessionAsync((await api.RegisterRepositoryAsync()).Id);
        await using var echo = await EchoServer.StartAsync();
        factory.Runner.TerminalFactory = (_, _, _, cancellationToken) => echo.ConnectAsync(cancellationToken);
        var address = new Uri(factory.Server.BaseAddress, $"/api/sessions/{session.Id}/terminal?columns=80&rows=24");

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => ConnectFrom("https://evil.example", address));
        using var opened = await ConnectFrom(factory.Server.BaseAddress.GetLeftPart(UriPartial.Authority), address);

        Assert.Contains("403", refused.Message, StringComparison.Ordinal);
        Assert.Equal(WebSocketState.Open, opened.State);
    }

    private Task<WebSocket> ConnectFrom(string origin, Uri address)
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers.Origin = origin;
        return client.ConnectAsync(address, Cancellation);
    }
}
