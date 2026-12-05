using System.Security.Claims;

namespace Anvil.Api.Access;

public sealed record CurrentUserResponse(string? Login);

public static class AccessEndpoints
{
    public static RouteGroupBuilder MapAccessEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/me", (ClaimsPrincipal user) => TypedResults.Ok(new CurrentUserResponse(user.Identity?.Name)));
        return api;
    }
}
