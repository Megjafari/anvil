using System.Net;
using System.Net.WebSockets;
using System.Text;
using Anvil.Runner.Api;
using Anvil.Runner.Sessions;
using Anvil.Runner.Tests.Api;

namespace Anvil.Runner.Tests.Ports;

public sealed class PortEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private readonly SessionId _id = SessionId.From(Guid.NewGuid());

    private Uri PortUri(int port, SessionId? id = null) => new(factory.Server.BaseAddress, $"/sessions/{id ?? _id}/ports/{port}");

    private async Task<WebSocket> ConnectAsync(int port, SessionId? id = null)
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers[ApiKeyEndpointFilter.HeaderName] = RunnerApiFactory.ApiKey;
        return await client.ConnectAsync(PortUri(port, id), Cancellation);
    }

    [Fact]
    public async Task Port_RejectsRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync(PortUri(3000), Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Port_RefusesUnknownSessionsAndPortsOutOfRange()
    {
        factory.Ports.AddSession(_id);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ConnectAsync(0));
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ConnectAsync(65536));
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ConnectAsync(3000, SessionId.From(Guid.NewGuid())));
    }

    [Fact]
    public async Task Port_CarriesBytesBothWaysAndReleasesThePortWhenClosed()
    {
        factory.Ports.AddSession(_id);
        using var socket = await ConnectAsync(5173);

        await socket.SendAsync(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n"), WebSocketMessageType.Binary, true, Cancellation);
        var buffer = new byte[1024];
        var received = await socket.ReceiveAsync(buffer, Cancellation);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, Cancellation);

        Assert.Equal("GET / HTTP/1.1\r\n\r\n", Encoding.ASCII.GetString(buffer, 0, received.Count));
        Assert.Contains(5173, factory.Ports.Ports);
        await factory.Ports.Released.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
    }
}
