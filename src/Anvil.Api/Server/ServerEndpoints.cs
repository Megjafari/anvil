using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Server;

public static class ServerEndpoints
{
    public static RouteGroupBuilder MapServerEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/server", GetAsync);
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
}
