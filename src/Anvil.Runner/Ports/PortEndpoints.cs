using System.Net.WebSockets;
using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Ports;

public static class PortEndpoints
{
    public static RouteGroupBuilder MapPortEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapGet("/{id}/ports/{port:int}", ConnectAsync);
        return sessions;
    }

    // One WebSocket carries one TCP connection to the port, as raw bytes.
    private static async Task<Results<EmptyHttpResult, BadRequest<string>, NotFound>> ConnectAsync(
        SessionId id,
        int port,
        HttpContext context,
        ISessionPorts ports,
        ILogger<ISessionPorts> logger,
        CancellationToken cancellationToken)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return TypedResults.BadRequest("Expected a WebSocket request.");
        }

        if (!PortCommand.IsValid(port))
        {
            return TypedResults.BadRequest($"The port must be between {PortCommand.Lowest} and {PortCommand.Highest}.");
        }

        var connection = await ports.ConnectAsync(id, port, cancellationToken);
        if (connection is null)
        {
            return TypedResults.NotFound();
        }

        await using (connection)
        {
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await using var tunnel = WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: false);
            await RelayAsync(connection, tunnel, socket, logger, cancellationToken);
        }

        return TypedResults.Empty;
    }

    private static async Task RelayAsync(Stream connection, Stream tunnel, WebSocket socket, ILogger logger, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var toPort = tunnel.CopyToAsync(connection, lifetime.Token);
        var fromPort = connection.CopyToAsync(tunnel, lifetime.Token);

        await Task.WhenAny(toPort, fromPort);
        await lifetime.CancelAsync();
        await CloseAsync(socket);
        await connection.DisposeAsync();

        foreach (var direction in new[] { toPort, fromPort })
        {
            try
            {
                await direction;
            }
            catch (Exception exception) when (exception is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException)
            {
                logger.LogDebug(exception, "A port connection ended");
            }
        }
    }

    private static async Task CloseAsync(WebSocket socket)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Port closed", timeout.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
        {
            // The other side is gone already.
        }
    }
}
