using k8s.Autorest;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Kubernetes;

public static class ClusterEndpoints
{
    public static RouteGroupBuilder MapClusterEndpoints(this RouteGroupBuilder cluster)
    {
        cluster.MapGet("/", ReadAsync);
        return cluster;
    }

    // 404 when the runner runs sessions with Docker and so has no cluster to show.
    private static async Task<Results<Ok<ClusterStatus>, NotFound, ProblemHttpResult>> ReadAsync(
        IServiceProvider services,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (services.GetService<ClusterReader>() is not { } reader)
        {
            return TypedResults.NotFound();
        }

        try
        {
            return TypedResults.Ok(await reader.ReadAsync(cancellationToken));
        }
        catch (HttpOperationException exception)
        {
            loggers.CreateLogger(nameof(ClusterEndpoints)).LogWarning(exception, "Could not read the cluster");
            return TypedResults.Problem(
                $"Kubernetes answered {(int?)exception.Response?.StatusCode} when reading the cluster. Check the runner's ClusterRole.",
                statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
