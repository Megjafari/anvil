using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Sessions;

public static class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder api)
    {
        var sessions = api.MapGroup("/sessions");

        sessions.MapGet("/", ListAsync);
        sessions.MapGet("/{id:guid}", GetAsync);
        sessions.MapGet("/{id:guid}/diff", GetDiffAsync);
        sessions.MapPost("/{id:guid}/push", PushAsync);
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

    private static async Task<Results<Ok<RunnerDiff>, NotFound, Conflict<string>, ProblemHttpResult>> GetDiffAsync(
        Guid id,
        SessionService sessions,
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        try
        {
            return session.IsRunning && await runner.FindDiffAsync(id, cancellationToken) is { } diff
                ? TypedResults.Ok(diff)
                : TypedResults.Conflict("The session is not running.");
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(SessionEndpoints)).LogWarning(exception, "Could not read the changes of session {SessionId}", id);
            return TypedResults.Problem("The runner could not read the changes.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<PushResponse>, NotFound, ValidationProblem, Conflict<string>, ProblemHttpResult>> PushAsync(
        Guid id,
        PushRequest request,
        SessionService sessions,
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(PushRequest.Message)] = [$"A commit message is required and at most {PushRequest.MessageMaxLength} characters."],
            });
        }

        var session = await sessions.FindAsync(id, cancellationToken);
        var cloneUrl = await sessions.FindCloneUrlAsync(id, cancellationToken);
        if (session is null || cloneUrl is null)
        {
            return TypedResults.NotFound();
        }

        try
        {
            var result = session.IsRunning ? await runner.PushAsync(id, request.Message!.Trim(), cancellationToken) : null;
            return result switch
            {
                null => TypedResults.Conflict("The session is not running."),
                { Succeeded: false } => TypedResults.Problem(
                    result.Output,
                    statusCode: StatusCodes.Status422UnprocessableEntity,
                    title: "The changes could not be pushed."),
                _ => TypedResults.Ok(PushResponse.For(result.Branch, cloneUrl)),
            };
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(SessionEndpoints)).LogWarning(exception, "Could not push the changes of session {SessionId}", id);
            return TypedResults.Problem("The runner could not push the changes.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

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
