using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Sessions;

public static class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder api)
    {
        var sessions = api.MapGroup("/sessions");

        sessions.MapGet("/", ListAsync);
        sessions.MapGet("/{id:guid}", GetAsync);
        sessions.MapPost("/", StartNewAsync);
        sessions.MapPost("/{id:guid}/start", RestartAsync);
        sessions.MapPost("/{id:guid}/stop", StopAsync);
        sessions.MapDelete("/{id:guid}", DeleteAsync);

        return api;
    }

    private static async Task<Ok<List<SessionResponse>>> ListAsync(
        SessionService sessions,
        CancellationToken cancellationToken)
    {
        var all = await sessions.ListAsync(cancellationToken);
        return TypedResults.Ok(all.Select(SessionResponse.From).ToList());
    }

    private static async Task<Results<Ok<SessionResponse>, NotFound>> GetAsync(
        Guid id,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        await sessions.FindAsync(id, cancellationToken) is { } session
            ? TypedResults.Ok(SessionResponse.From(session))
            : TypedResults.NotFound();

    private static async Task<Results<Created<SessionResponse>, ValidationProblem>> StartNewAsync(
        StartSessionRequest request,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        await sessions.StartNewAsync(request.RepositoryId, cancellationToken) is { } session
            ? TypedResults.Created($"/api/sessions/{session.Id}", SessionResponse.From(session))
            : TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartSessionRequest.RepositoryId)] = ["No repository with this id exists."],
            });

    private static async Task<Results<Ok<SessionResponse>, NotFound>> RestartAsync(
        Guid id,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        await sessions.RestartAsync(id, cancellationToken) is { } session
            ? TypedResults.Ok(SessionResponse.From(session))
            : TypedResults.NotFound();

    private static async Task<Results<Ok<SessionResponse>, NotFound>> StopAsync(
        Guid id,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        await sessions.StopAsync(id, cancellationToken) is { } session
            ? TypedResults.Ok(SessionResponse.From(session))
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        await sessions.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
}
