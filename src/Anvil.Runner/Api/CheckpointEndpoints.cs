using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public sealed record CreatedCheckpointResponse(string Id);

public static class CheckpointEndpoints
{
    public static RouteGroupBuilder MapCheckpointEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapGet("/{id}/checkpoints", ListAsync);
        sessions.MapPost("/{id}/checkpoints", CreateAsync);
        sessions.MapGet("/{id}/checkpoints/{checkpointId}/changes", ReadChangesAsync);
        sessions.MapPost("/{id}/checkpoints/{checkpointId}/restore", RestoreAsync);

        return sessions;
    }

    private static Task<Results<Ok<IReadOnlyList<SessionCheckpoint>>, NotFound, ProblemHttpResult>> ListAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        Answer<IReadOnlyList<SessionCheckpoint>>(async () => await runtime.ListCheckpointsAsync(id, cancellationToken));

    private static Task<Results<Ok<CreatedCheckpointResponse>, NotFound, ProblemHttpResult>> CreateAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        Answer(async () => await runtime.CreateCheckpointAsync(id, cancellationToken) is { } checkpointId
            ? new CreatedCheckpointResponse(checkpointId)
            : null);

    private static Task<Results<Ok<CheckpointChanges>, NotFound, ProblemHttpResult>> ReadChangesAsync(
        SessionId id,
        string checkpointId,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        Answer(async () => WorkspaceCheckpoints.IsValidId(checkpointId)
            ? await runtime.ReadCheckpointChangesAsync(id, checkpointId, cancellationToken)
            : null);

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RestoreAsync(
        SessionId id,
        string checkpointId,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        try
        {
            return WorkspaceCheckpoints.IsValidId(checkpointId) && await runtime.RestoreCheckpointAsync(id, checkpointId, cancellationToken)
                ? TypedResults.NoContent()
                : TypedResults.NotFound();
        }
        catch (CheckpointsUnavailableException exception)
        {
            return Outdated(exception);
        }
    }

    // Not found when the session is not running or has no such checkpoint.
    private static async Task<Results<Ok<T>, NotFound, ProblemHttpResult>> Answer<T>(Func<Task<T?>> read)
        where T : class
    {
        try
        {
            return await read() is { } value ? TypedResults.Ok(value) : TypedResults.NotFound();
        }
        catch (CheckpointsUnavailableException exception)
        {
            return Outdated(exception);
        }
    }

    private static ProblemHttpResult Outdated(CheckpointsUnavailableException exception) =>
        TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status409Conflict);
}
