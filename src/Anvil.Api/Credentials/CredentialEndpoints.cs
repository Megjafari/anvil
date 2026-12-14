using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Credentials;

public enum CredentialKind
{
    ClaudeCode,
    GitHub,
}

public sealed record CredentialRequest(string? Value);

public static class CredentialEndpoints
{
    private const int MaxLength = 4096;

    public static RouteGroupBuilder MapCredentialEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/credentials", GetAsync);
        api.MapPut("/credentials/{kind}", SetAsync);
        return api;
    }

    private static async Task<Results<Ok<RunnerCredentials>, ProblemHttpResult>> GetAsync(
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await runner.GetCredentialsAsync(cancellationToken));
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(CredentialEndpoints)).LogWarning(exception, "Could not read which tokens are set");
            return TypedResults.Problem("The runner could not say which tokens are set.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    // The token goes into a header and an environment variable, so it may hold no spaces or control characters.
    private static async Task<Results<NoContent, ValidationProblem, Conflict<string>, ProblemHttpResult>> SetAsync(
        CredentialKind kind,
        CredentialRequest request,
        IRunnerClient runner,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        var value = request.Value?.Trim() ?? "";
        var error = value.Length == 0 ? "Enter the token."
            : value.Length > MaxLength ? $"A token is at most {MaxLength} characters."
            : value.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)) ? "A token has no spaces or line breaks."
            : null;
        if (error is not null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["value"] = [error] });
        }

        try
        {
            await runner.SetCredentialAsync(kind, value, cancellationToken);
            return TypedResults.NoContent();
        }
        catch (InvalidOperationException exception)
        {
            return TypedResults.Conflict(exception.Message);
        }
        catch (HttpRequestException exception)
        {
            loggers.CreateLogger(nameof(CredentialEndpoints)).LogWarning(exception, "Could not save the {Kind} token", kind);
            return TypedResults.Problem("The runner could not save the token.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
