using Anvil.Runner.Credentials;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public sealed record CredentialValue(string? Value);

public static class CredentialEndpoints
{
    public static RouteGroupBuilder MapCredentialEndpoints(this RouteGroupBuilder credentials)
    {
        credentials.MapGet("/", async Task<Ok<CredentialStatus>> (ICredentialStore store, CancellationToken cancellationToken) =>
            TypedResults.Ok(await store.GetStatusAsync(cancellationToken)));
        credentials.MapPut("/{kind}", SetAsync);
        return credentials;
    }

    private static async Task<Results<NoContent, ValidationProblem, Conflict<string>>> SetAsync(
        CredentialKind kind,
        CredentialValue body,
        ICredentialStore store,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Value))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["value"] = ["Enter the token."] });
        }

        try
        {
            await store.SetAsync(kind, body.Value.Trim(), cancellationToken);
            return TypedResults.NoContent();
        }
        catch (InvalidOperationException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
    }
}
