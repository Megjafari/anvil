using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Terminal;

public static class TerminalEndpoints
{
    public static RouteGroupBuilder MapTerminalEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapGet("/{id}/terminal", AttachTerminalAsync);
        return sessions;
    }

    private static async Task<Results<EmptyHttpResult, BadRequest<string>, NotFound>> AttachTerminalAsync(
        SessionId id,
        int columns,
        int rows,
        HttpContext context,
        ITerminalAttacher attacher,
        TerminalBridge bridge,
        CancellationToken cancellationToken)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return TypedResults.BadRequest("Expected a WebSocket request.");
        }

        if (!TerminalSize.TryCreate(columns, rows, out var size))
        {
            return TypedResults.BadRequest("Columns and rows must be between 1 and 1000.");
        }

        await using var terminal = await attacher.AttachAsync(id, size, cancellationToken);
        if (terminal is null)
        {
            return TypedResults.NotFound();
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        await bridge.RunAsync(socket, terminal, cancellationToken);
        return TypedResults.Empty;
    }
}
