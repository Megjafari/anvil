using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Sessions;

public static class CheckpointEndpoints
{
    private const string NotRunning = "The session is not running.";

    public static RouteGroupBuilder MapCheckpointEndpoints(this RouteGroupBuilder api)
    {
        var checkpoints = api.MapGroup("/sessions/{id:guid}/checkpoints");

        checkpoints.MapGet("/", ListAsync);
        checkpoints.MapPost("/", CreateAsync);
        checkpoints.MapGet("/{checkpointId}/changes", ReadChangesAsync);
        checkpoints.MapPost("/{checkpointId}/restore", RestoreAsync);

        return api;
    }

    private static Task<Results<Ok<IReadOnlyList<RunnerCheckpoint>>, NotFound, Conflict<string>, ProblemHttpResult>> ListAsync(
        Guid id,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken) =>
        CallAsync(id, sessions, () => runner.ListCheckpointsAsync(id, cancellationToken), cancellationToken);

    private static Task<Results<Ok<RunnerCreatedCheckpoint>, NotFound, Conflict<string>, ProblemHttpResult>> CreateAsync(
        Guid id,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken) =>
        CallAsync(id, sessions, () => runner.CreateCheckpointAsync(id, cancellationToken), cancellationToken);

    private static Task<Results<Ok<RunnerCheckpointChanges>, NotFound, Conflict<string>, ProblemHttpResult>> ReadChangesAsync(
        Guid id,
        string checkpointId,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken) =>
        CallAsync(id, sessions, () => runner.FindCheckpointChangesAsync(id, checkpointId, cancellationToken), cancellationToken);

    // Refused while Claude is working, since it would keep editing files that are being replaced.
    private static async Task<Results<NoContent, NotFound, Conflict<string>, ProblemHttpResult>> RestoreAsync(
        Guid id,
        string checkpointId,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        if (!session.IsRunning)
        {
            return TypedResults.Conflict(NotRunning);
        }

        if (session.Activity == SessionActivity.Working)
        {
            return TypedResults.Conflict("Claude is working. Restore once it has stopped.");
        }

        try
        {
            return await runner.RestoreCheckpointAsync(id, checkpointId, cancellationToken)
                ? TypedResults.NoContent()
                : TypedResults.NotFound();
        }
        catch (CheckpointsUnavailableException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    // Null from the runner while the session runs means there is no such checkpoint.
    private static async Task<Results<Ok<T>, NotFound, Conflict<string>, ProblemHttpResult>> CallAsync<T>(
        Guid id,
        SessionService sessions,
        Func<Task<T?>> call,
        CancellationToken cancellationToken)
        where T : class
    {
        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        if (!session.IsRunning)
        {
            return TypedResults.Conflict(NotRunning);
        }

        try
        {
            return await call() is { } value ? TypedResults.Ok(value) : TypedResults.NotFound();
        }
        catch (CheckpointsUnavailableException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    private static ProblemHttpResult RunnerUnavailable() =>
        TypedResults.Problem("The runner could not reach the session.", statusCode: StatusCodes.Status502BadGateway);
}
