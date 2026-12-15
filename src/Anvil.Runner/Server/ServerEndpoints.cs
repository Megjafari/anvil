using Microsoft.AspNetCore.Http.HttpResults;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Server;

public static class ServerEndpoints
{
    public static RouteGroupBuilder MapServerEndpoints(this RouteGroupBuilder server)
    {
        server.MapGet("/", async Task<Ok<ServerUsage>> (ISessionRuntime runtime, CancellationToken cancellationToken) =>
            TypedResults.Ok(await ServerUsageReader.ReadAsync(runtime, cancellationToken)));
        server.MapGet("/agent-images", async Task<Ok<IReadOnlyList<AgentImageStatus>>> (AgentImageCheck check, CancellationToken cancellationToken) =>
            TypedResults.Ok(await check.CheckAsync(cancellationToken)));
        return server;
    }
}
