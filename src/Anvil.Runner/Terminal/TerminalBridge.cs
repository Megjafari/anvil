using System.Buffers;
using System.Net.WebSockets;

namespace Anvil.Runner.Terminal;

public sealed class TerminalBridge(ILogger<TerminalBridge> logger)
{
    private const int BufferSize = 16 * 1024;
    private const int MaximumControlMessageSize = 4 * 1024;

    public async Task RunAsync(WebSocket socket, ITerminalConnection terminal, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var output = ForwardOutputAsync(terminal, socket, lifetime.Token);
        var input = ForwardInputAsync(socket, terminal, lifetime.Token);

        await Task.WhenAny(output, input);
        await lifetime.CancelAsync();
        await CloseAsync(socket);
        await ObserveAsync(output, input);
    }

    private static async Task ForwardOutputAsync(
        ITerminalConnection terminal,
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            int read;
            while ((read = await terminal.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await socket.SendAsync(
                    buffer.AsMemory(0, read),
                    WebSocketMessageType.Binary,
                    endOfMessage: true,
                    cancellationToken);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task ForwardInputAsync(
        WebSocket socket,
        ITerminalConnection terminal,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        var controlMessage = new ArrayBufferWriter<byte>();
        try
        {
            while (true)
            {
                var received = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken);
                var payload = buffer.AsMemory(0, received.Count);

                switch (received.MessageType)
                {
                    case WebSocketMessageType.Close:
                        return;
                    case WebSocketMessageType.Binary:
                        await terminal.WriteAsync(payload, cancellationToken);
                        break;
                    case WebSocketMessageType.Text:
                        await ApplyControlMessageAsync(controlMessage, payload, received.EndOfMessage, terminal, cancellationToken);
                        break;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task ApplyControlMessageAsync(
        ArrayBufferWriter<byte> controlMessage,
        ReadOnlyMemory<byte> fragment,
        bool endOfMessage,
        ITerminalConnection terminal,
        CancellationToken cancellationToken)
    {
        if (controlMessage.WrittenCount + fragment.Length > MaximumControlMessageSize)
        {
            controlMessage.Clear();
            return;
        }

        controlMessage.Write(fragment.Span);
        if (!endOfMessage)
        {
            return;
        }

        var isResize = TerminalControlMessage.TryReadResize(controlMessage.WrittenSpan, out var size);
        controlMessage.Clear();
        if (isResize)
        {
            await terminal.ResizeAsync(size, cancellationToken);
        }
    }

    private async Task CloseAsync(WebSocket socket)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Terminal closed", timeout.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
        {
            logger.LogDebug(exception, "Could not close terminal socket cleanly");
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
                logger.LogDebug(exception, "Terminal forwarding ended");
            }
        }
    }
}
