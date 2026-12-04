using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder routes)
    {
        var sessions = routes.MapGroup("/sessions").AddEndpointFilter<ApiKeyEndpointFilter>();

        sessions.MapGet("/", ListSessionsAsync);
        sessions.MapGet("/{id}", GetSessionAsync);
        sessions.MapPut("/{id}", StartSessionAsync);
        sessions.MapPost("/{id}/stop", StopSessionAsync);
        sessions.MapDelete("/{id}", DeleteSessionAsync);

        return routes;
    }

    private static async Task<Ok<List<SessionResponse>>> ListSessionsAsync(
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        var sessions = await runtime.ListAsync(cancellationToken);
        return TypedResults.Ok(sessions.Select(SessionResponse.From).ToList());
    }

    private static async Task<Results<Ok<SessionResponse>, NotFound>> GetSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.FindAsync(id, cancellationToken) is { } session
            ? TypedResults.Ok(SessionResponse.From(session))
            : TypedResults.NotFound();

    private static async Task<Ok<SessionResponse>> StartSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(SessionResponse.From(await runtime.StartAsync(id, cancellationToken)));

    private static async Task<Results<NoContent, NotFound>> StopSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.StopAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> DeleteSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
}
