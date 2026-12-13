using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Server;

public static class ServerEndpoints
{
    public static RouteGroupBuilder MapServerEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/server", GetAsync);
        api.MapGet("/server/containers", ListContainersAsync);
        api.MapGet("/cluster", GetClusterAsync);
        api.MapDelete("/server/containers/{sessionId:guid}", RemoveContainerAsync);
        return api;
    }

    private static async Task<Results<Ok<RunnerServer>, ProblemHttpResult>> GetAsync(
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await runner.GetServerAsync(cancellationToken));
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(ServerEndpoints)).LogWarning(exception, "Could not read the server's usage");
            return TypedResults.Problem("The runner could not read the server's usage.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<ClusterResponse>, ProblemHttpResult>> GetClusterAsync(
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(new ClusterResponse(await runner.GetClusterAsync(cancellationToken)));
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(ServerEndpoints)).LogWarning(exception, "Could not read the cluster");
            return TypedResults.Problem("The runner could not read the cluster. Check its ClusterRole.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<List<ContainerResponse>>, ProblemHttpResult>> ListContainersAsync(
        IRunnerClient runner,
        AnvilDbContext db,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RunnerSession> containers;
        try
        {
            containers = await runner.ListSessionsAsync(cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(ServerEndpoints)).LogWarning(exception, "Could not list the runner's containers");
            return TypedResults.Problem("The runner could not list its containers.", statusCode: StatusCodes.Status502BadGateway);
        }

        var ids = containers.Select(container => container.SessionId).OfType<Guid>().ToList();
        var known = await db.Sessions.Where(session => ids.Contains(session.Id)).Select(session => session.Id).ToListAsync(cancellationToken);
        return TypedResults.Ok(containers
            .Where(container => container.SessionId is not null)
            .Select(container => new ContainerResponse(
                container.SessionId.GetValueOrDefault(),
                container.State,
                container.CreatedAt,
                known.Contains(container.SessionId.GetValueOrDefault())))
            .ToList());
    }

    // Only a container Anvil does not know: a session's own goes with the session, so its record and work stay in step.
    private static async Task<Results<NoContent, Conflict<string>, ProblemHttpResult>> RemoveContainerAsync(
        Guid sessionId,
        IRunnerClient runner,
        AnvilDbContext db,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (await db.Sessions.AnyAsync(session => session.Id == sessionId, cancellationToken))
        {
            return TypedResults.Conflict("This container belongs to a session. Delete the session instead.");
        }

        try
        {
            await runner.DeleteSessionAsync(sessionId, cancellationToken);
            return TypedResults.NoContent();
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(ServerEndpoints)).LogWarning(exception, "Could not remove the container of session {SessionId}", sessionId);
            return TypedResults.Problem("The runner could not remove the container.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
