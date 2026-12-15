using Anvil.Runner.GitHub;
using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public static class GitHubEndpoints
{
    public static RouteGroupBuilder MapGitHubEndpoints(this RouteGroupBuilder github)
    {
        github.MapGet("/repositories", ListRepositoriesAsync);
        github.MapGet("/pull-requests/{id}", FindPullRequestAsync);
        github.MapGet("/contributions", ContributionsAsync);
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

    private static async Task<Results<Ok<GitHubContributions>, ProblemHttpResult>> ContributionsAsync(
        IGitHubRepositorySource source,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await source.ContributionsAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is GitHubUnavailableException or HttpRequestException)
        {
            loggers.CreateLogger(nameof(GitHubEndpoints)).LogWarning(exception, "Could not read GitHub contributions");
            var detail = exception is GitHubUnavailableException ? exception.Message : "GitHub could not be reached.";
            return TypedResults.Problem(detail, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    // Only a session's own branch, so the runner's token answers nothing else about the repository.
    private static async Task<Results<Ok<GitHubPullRequest>, NotFound, ValidationProblem, ProblemHttpResult>> FindPullRequestAsync(
        SessionId id,
        string? repository,
        IGitHubRepositorySource source,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (!RepositoryUrl.TryParse(repository, out var repositoryUrl))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(repository)] = ["A plain https repository URL is required."],
            });
        }

        try
        {
            return await source.FindPullRequestAsync(repositoryUrl, SessionNaming.BranchName(id), cancellationToken) is { } pullRequest
                ? TypedResults.Ok(pullRequest)
                : TypedResults.NotFound();
        }
        catch (Exception exception) when (exception is GitHubUnavailableException or HttpRequestException)
        {
            loggers.CreateLogger(nameof(GitHubEndpoints)).LogWarning(exception, "Could not look up the pull request of session {SessionId}", id);
            var detail = exception is GitHubUnavailableException ? exception.Message : "GitHub could not be reached.";
            return TypedResults.Problem(detail, statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
