using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public sealed record StartRunRequest(string? Name, string? Command);

public sealed record StartedRunResponse(string Id);

public static class RunEndpoints
{
    public static RouteGroupBuilder MapRunEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapPost("/{id}/runs", StartAsync);
        sessions.MapGet("/{id}/runs", ListAsync);
        sessions.MapGet("/{id}/runs/{runId}", ReadAsync);
        sessions.MapPost("/{id}/runs/{runId}/stop", StopAsync);

        return sessions;
    }

    private static async Task<Results<Ok<StartedRunResponse>, NotFound, Conflict<string>, ValidationProblem>> StartAsync(
        SessionId id,
        StartRunRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (!WorkspaceRuns.IsValidText(request.Name, WorkspaceRuns.NameMaxLength)
            || !WorkspaceRuns.IsValidText(request.Command, WorkspaceRuns.CommandMaxLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartRunRequest.Command)] =
                    [$"A name and a command on one line, at most {WorkspaceRuns.CommandMaxLength} characters, are required."],
            });
        }

        return await runtime.StartRunAsync(id, request.Name!, request.Command!, cancellationToken) switch
        {
            null => TypedResults.NotFound(),
            (true, var runId) => TypedResults.Ok(new StartedRunResponse(runId)),
            _ => TypedResults.Conflict("Another run is still going."),
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<SessionRun>>, NotFound>> ListAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.ListRunsAsync(id, cancellationToken) is { } runs ? TypedResults.Ok(runs) : TypedResults.NotFound();

    private static async Task<Results<Ok<RunOutput>, NotFound>> ReadAsync(
        SessionId id,
        string runId,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        WorkspaceRuns.IsValidId(runId) && await runtime.ReadRunAsync(id, runId, cancellationToken) is { } run
            ? TypedResults.Ok(run)
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> StopAsync(
        SessionId id,
        string runId,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        WorkspaceRuns.IsValidId(runId) && await runtime.StopRunAsync(id, runId, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
