using System.Net;
using Anvil.Api.Preview;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Api.Tests.Preview;

// The test server reports port 0, so here every request arrives on the preview port.
public sealed class PreviewApiFactory : ApiFactory
{
    protected override void ConfigureAnvil(IWebHostBuilder builder) => builder.UseSetting("Preview:Port", "0");
}

public sealed class PreviewProxyTests(PreviewApiFactory factory) : IClassFixture<PreviewApiFactory>, IAsyncLifetime
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly HttpClient _http = factory.CreateClient();

    private SessionPreview Preview => factory.Services.GetRequiredService<SessionPreview>();

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
    {
        Preview.Close();
        factory.Runner.PortFactory = null;
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Preview_ForwardsToThePortWithoutTheUsersLogin()
    {
        await using var app = await FakeApp.StartAsync();
        var sessionId = Guid.NewGuid();
        (Guid, int)? connected = null;
        factory.Runner.PortFactory = (id, port, cancellationToken) =>
        {
            connected = (id, port);
            return app.ConnectAsync(cancellationToken);
        };
        Preview.Show(sessionId, 5173);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/src/main.tsx?v=1");
        request.Headers.Add("Tailscale-User-Login", "someone@example.com");
        var response = await _http.SendAsync(request, Cancellation);
        var body = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((sessionId, 5173), connected);
        Assert.StartsWith("GET /src/main.tsx?v=1 HTTP/1.1", body, StringComparison.Ordinal);
        Assert.Contains("Host: localhost:5173", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Tailscale", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Preview_NeverServesAnvilsOwnApi()
    {
        var response = await _http.GetAsync("/api/repositories", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("No preview is open", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Preview_ExplainsWhenNothingAnswers()
    {
        Preview.Show(Guid.NewGuid(), 3000);

        var response = await _http.GetAsync("/", Cancellation);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("port 3000", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Preview_RefusesOtherSites()
    {
        Preview.Show(Guid.NewGuid(), 3000);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        var response = await _http.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
