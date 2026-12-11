using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Sessions;

public enum RunKind
{
    Build,
    Test,
}

// The browser names one of the repository's commands and never sends a command of its own.
public sealed record StartRunRequest(RunKind? Kind);

public static class RunEndpoints
{
    private const string NotRunning = "The session is not running.";

    public static RouteGroupBuilder MapRunEndpoints(this RouteGroupBuilder api)
    {
        var runs = api.MapGroup("/sessions/{id:guid}/runs");

        runs.MapGet("/", ListAsync);
        runs.MapPost("/", StartAsync);
        runs.MapGet("/{runId:guid}", ReadAsync);
        runs.MapPost("/{runId:guid}/stop", StopAsync);

        return api;
    }

    private static async Task<Results<Ok<IReadOnlyList<RunnerRun>>, NotFound, Conflict<string>, ProblemHttpResult>> ListAsync(
        Guid id,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        try
        {
            return session.IsRunning && await runner.ListRunsAsync(id, cancellationToken) is { } runs
                ? TypedResults.Ok(runs)
                : TypedResults.Conflict(NotRunning);
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    private static async Task<Results<Ok<RunnerStartedRun>, NotFound, Conflict<string>, ValidationProblem, ProblemHttpResult>> StartAsync(
        Guid id,
        StartRunRequest request,
        SessionService sessions,
        RepositoryService repositories,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        var repository = await repositories.FindAsync(session.RepositoryId, cancellationToken);
        var command = request.Kind switch
        {
            RunKind.Build => repository?.BuildCommand,
            RunKind.Test => repository?.TestCommand,
            _ => null,
        };
        if (command is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartRunRequest.Kind)] = ["The repository has no such command. Set it under Repositories."],
            });
        }

        try
        {
            return (session.IsRunning ? await runner.StartRunAsync(id, request.Kind.ToString()!, command, cancellationToken) : null) switch
            {
                null => TypedResults.Conflict(NotRunning),
                { Id: null } => TypedResults.Conflict("Another run is still going."),
                var started => TypedResults.Ok(started),
            };
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    private static async Task<Results<Ok<RunnerRunOutput>, NotFound, ProblemHttpResult>> ReadAsync(
        Guid id,
        Guid runId,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        try
        {
            return await sessions.FindAsync(id, cancellationToken) is { IsRunning: true }
                && await runner.FindRunAsync(id, runId, cancellationToken) is { } run
                    ? TypedResults.Ok(run)
                    : TypedResults.NotFound();
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> StopAsync(
        Guid id,
        Guid runId,
        SessionService sessions,
        IRunnerClient runner,
        CancellationToken cancellationToken)
    {
        try
        {
            return await sessions.FindAsync(id, cancellationToken) is { IsRunning: true }
                && await runner.StopRunAsync(id, runId, cancellationToken)
                    ? TypedResults.NoContent()
                    : TypedResults.NotFound();
        }
        catch (HttpRequestException)
        {
            return RunnerUnavailable();
        }
    }

    private static ProblemHttpResult RunnerUnavailable() =>
        TypedResults.Problem("The runner could not reach the session.", statusCode: StatusCodes.Status502BadGateway);
}
