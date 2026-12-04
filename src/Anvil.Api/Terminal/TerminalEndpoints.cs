using System.Net.WebSockets;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Terminal;

public static class TerminalEndpoints
{
    public static RouteGroupBuilder MapTerminalEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/sessions/{id:guid}/terminal", AttachAsync);
        return api;
    }

    private static async Task<Results<EmptyHttpResult, BadRequest<string>, NotFound, Conflict<string>, ProblemHttpResult>> AttachAsync(
        Guid id,
        int columns,
        int rows,
        HttpContext context,
        SessionService sessions,
        IRunnerClient runner,
        WebSocketRelay relay,
        ILogger<WebSocketRelay> logger,
        CancellationToken cancellationToken)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return TypedResults.BadRequest("Expected a WebSocket request.");
        }

        var session = await sessions.FindAsync(id, cancellationToken);
        if (session is null)
        {
            return TypedResults.NotFound();
        }

        if (!session.IsRunning)
        {
            return TypedResults.Conflict($"Session is {session.State}.");
        }

        WebSocket upstream;
        try
        {
            upstream = await runner.ConnectTerminalAsync(id, columns, rows, cancellationToken);
        }
        catch (WebSocketException exception)
        {
            logger.LogWarning(exception, "The runner refused a terminal for session {SessionId}", id);
            return TypedResults.Problem("The runner could not attach a terminal.", statusCode: StatusCodes.Status502BadGateway);
        }

        using (upstream)
        using (var client = await context.WebSockets.AcceptWebSocketAsync())
        {
            await relay.RunAsync(client, upstream, cancellationToken);
        }

        return TypedResults.Empty;
    }
}
