using System.Net;
using System.Net.WebSockets;
using System.Text;
using Anvil.Runner.Api;
using Anvil.Runner.Sessions;
using Anvil.Runner.Tests.Api;

namespace Anvil.Runner.Tests.Terminal;

public sealed class TerminalEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private readonly SessionId _id = SessionId.From(Guid.NewGuid());

    private Uri TerminalUri(int columns = 80, int rows = 24) =>
        new(factory.Server.BaseAddress, $"/sessions/{_id}/terminal?columns={columns}&rows={rows}");

    private async Task<WebSocket> ConnectAsync()
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers[ApiKeyEndpointFilter.HeaderName] = RunnerApiFactory.ApiKey;
        return await client.ConnectAsync(TerminalUri(), Cancellation);
    }

    [Fact]
    public async Task Terminal_RejectsRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync(TerminalUri(), Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Terminal_RejectsPlainHttpRequests()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        factory.Terminals.AddSession(_id);

        var response = await client.GetAsync(TerminalUri(), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Terminal_RefusesToConnectToUnknownSession()
    {
        await Assert.ThrowsAnyAsync<InvalidOperationException>(ConnectAsync);
    }

    [Fact]
    public async Task Terminal_ForwardsInputAndOutputAsBinaryFrames()
    {
        factory.Terminals.AddSession(_id);
        using var socket = await ConnectAsync();

        await socket.SendAsync(Encoding.UTF8.GetBytes("ls -la\r"), WebSocketMessageType.Binary, true, Cancellation);
        var buffer = new byte[1024];
        var received = await socket.ReceiveAsync(buffer, Cancellation);

        Assert.Equal(WebSocketMessageType.Binary, received.MessageType);
        Assert.Equal("ls -la\r", Encoding.UTF8.GetString(buffer, 0, received.Count));
    }

    [Fact]
    public async Task Terminal_AppliesInitialSizeAndResizeMessages()
    {
        factory.Terminals.AddSession(_id);
        using var socket = await ConnectAsync();

        await socket.SendAsync(
            Encoding.UTF8.GetBytes("""{"type":"resize","columns":120,"rows":40}"""),
            WebSocketMessageType.Text,
            true,
            Cancellation);
        await socket.SendAsync(Encoding.UTF8.GetBytes("x"), WebSocketMessageType.Binary, true, Cancellation);
        await socket.ReceiveAsync(new byte[16], Cancellation);

        var sizes = factory.Terminals.TerminalFor(_id).Sizes.Select(size => (size.Columns, size.Rows));
        Assert.Equal([(80, 24), (120, 40)], sizes);
    }

    [Fact]
    public async Task Terminal_ClosesSocketWhenTerminalEnds()
    {
        factory.Terminals.AddSession(_id);
        using var socket = await ConnectAsync();

        factory.Terminals.TerminalFor(_id).EndOutput();
        var received = await socket.ReceiveAsync(new byte[16], Cancellation);

        Assert.Equal(WebSocketMessageType.Close, received.MessageType);
        await factory.Terminals.TerminalFor(_id).Disposed.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
    }

    [Fact]
    public async Task Terminal_ReleasesTerminalWhenClientDisconnects()
    {
        factory.Terminals.AddSession(_id);
        using var socket = await ConnectAsync();

        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", Cancellation);

        await factory.Terminals.TerminalFor(_id).Disposed.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
    }
}
