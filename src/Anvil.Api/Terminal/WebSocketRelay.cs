using System.Buffers;
using System.Net.WebSockets;

namespace Anvil.Api.Terminal;

public sealed class WebSocketRelay(ILogger<WebSocketRelay> logger)
{
    private const int BufferSize = 16 * 1024;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    public async Task RunAsync(WebSocket client, WebSocket upstream, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var toUpstream = ForwardAsync(client, upstream, lifetime.Token);
        var toClient = ForwardAsync(upstream, client, lifetime.Token);

        var finished = await Task.WhenAny(toUpstream, toClient);
        await lifetime.CancelAsync();
        await CloseAsync(client, StatusOf(finished == toClient ? upstream : client));
        await CloseAsync(upstream, WebSocketCloseStatus.NormalClosure);
        await ObserveAsync(toUpstream, toClient);
    }

    private static async Task ForwardAsync(WebSocket source, WebSocket destination, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            while (true)
            {
                var received = await source.ReceiveAsync(buffer.AsMemory(), cancellationToken);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                await destination.SendAsync(
                    buffer.AsMemory(0, received.Count),
                    received.MessageType,
                    received.EndOfMessage,
                    cancellationToken);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static WebSocketCloseStatus StatusOf(WebSocket closedSide) =>
        closedSide.CloseStatus ?? WebSocketCloseStatus.NormalClosure;

    private async Task CloseAsync(WebSocket socket, WebSocketCloseStatus status)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        using var timeout = new CancellationTokenSource(CloseTimeout);
        try
        {
            await socket.CloseOutputAsync(status, "Terminal closed", timeout.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
        {
            logger.LogDebug(exception, "Could not close a terminal socket cleanly");
        }
    }

    private async Task ObserveAsync(params Task[] forwarders)
    {
        foreach (var forwarder in forwarders)
        {
            try
            {
                await forwarder;
            }
            catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
            {
                logger.LogDebug(exception, "Terminal relay ended");
            }
        }
    }
}
