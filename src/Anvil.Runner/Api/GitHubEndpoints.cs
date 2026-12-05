using Anvil.Runner.GitHub;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public static class GitHubEndpoints
{
    public static RouteGroupBuilder MapGitHubEndpoints(this RouteGroupBuilder github)
    {
        github.MapGet("/repositories", ListRepositoriesAsync);
        return github;
    }

    private static async Task<Results<Ok<GitHubRepositoryList>, ProblemHttpResult>> ListRepositoriesAsync(
        IGitHubRepositorySource source,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await source.ListAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is GitHubUnavailableException or HttpRequestException)
        {
            loggers.CreateLogger(nameof(GitHubEndpoints)).LogWarning(exception, "Could not list GitHub repositories");
            var detail = exception is GitHubUnavailableException ? exception.Message : "GitHub could not be reached.";
            return TypedResults.Problem(detail, statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
