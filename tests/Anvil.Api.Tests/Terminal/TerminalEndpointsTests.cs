using System.Net;
using System.Net.WebSockets;
using System.Text;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Terminal;

public sealed class TerminalEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    private Task<WebSocket> ConnectAsync(Guid sessionId) =>
        factory.Server.CreateWebSocketClient().ConnectAsync(
            new Uri(factory.Server.BaseAddress, $"/api/sessions/{sessionId}/terminal?columns=80&rows=24"),
            Cancellation);

    [Fact]
    public async Task Terminal_RelaysFramesToTheRunnerAndBack()
    {
        await using var echo = await EchoServer.StartAsync();
        factory.Runner.TerminalFactory = (_, _, _, cancellationToken) => echo.ConnectAsync(cancellationToken);
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        using var socket = await ConnectAsync(session.Id);

        await socket.SendAsync(Encoding.UTF8.GetBytes("ls\r"), WebSocketMessageType.Binary, true, Cancellation);
        await socket.SendAsync(Encoding.UTF8.GetBytes("""{"type":"resize"}"""), WebSocketMessageType.Text, true, Cancellation);
        var buffer = new byte[256];
        var binary = await socket.ReceiveAsync(buffer, Cancellation);
        var binaryText = Encoding.UTF8.GetString(buffer, 0, binary.Count);
        var text = await socket.ReceiveAsync(buffer, Cancellation);

        Assert.Equal((WebSocketMessageType.Binary, "ls\r"), (binary.MessageType, binaryText));
        Assert.Equal(WebSocketMessageType.Text, text.MessageType);
    }

    [Fact]
    public async Task Terminal_ClosesRunnerSocketWhenClientLeaves()
    {
        await using var echo = await EchoServer.StartAsync();
        factory.Runner.TerminalFactory = (_, _, _, cancellationToken) => echo.ConnectAsync(cancellationToken);
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        using var socket = await ConnectAsync(session.Id);

        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", Cancellation);

        Assert.Equal(WebSocketCloseStatus.NormalClosure, await echo.ClientClosed.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation));
    }

    [Fact]
    public async Task Terminal_IsRefusedForStoppedSession()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        await _api.PostSessionAsync(session.Id, "stop");

        var response = await _api.Http.GetAsync($"/api/sessions/{session.Id}/terminal?columns=80&rows=24", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ConnectAsync(session.Id));
    }

    [Fact]
    public async Task Terminal_IsRefusedForUnknownSession()
    {
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => ConnectAsync(Guid.NewGuid()));
    }
}
