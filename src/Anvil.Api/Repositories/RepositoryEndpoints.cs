using Anvil.Api.Runner;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Api.Repositories;

public static class RepositoryEndpoints
{
    public static RouteGroupBuilder MapRepositoryEndpoints(this RouteGroupBuilder api)
    {
        var repositories = api.MapGroup("/repositories");

        repositories.MapGet("/", ListAsync);
        repositories.MapGet("/github", ListOnGitHubAsync);
        repositories.MapPost("/", RegisterAsync);
        repositories.MapDelete("/{id:guid}", RemoveAsync);

        return api;
    }

    private static async Task<Ok<List<RepositoryResponse>>> ListAsync(
        RepositoryService repositories,
        CancellationToken cancellationToken)
    {
        var all = await repositories.ListAsync(cancellationToken);
        return TypedResults.Ok(all.Select(RepositoryResponse.From).ToList());
    }

    private static async Task<Results<Ok<GitHubRepositoriesResponse>, ProblemHttpResult>> ListOnGitHubAsync(
        GitHubRepositoryCatalog catalog,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await catalog.ListAsync(cancellationToken));
        }
        catch (GitHubUnavailableException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
        }
        catch (HttpRequestException)
        {
            return TypedResults.Problem("The runner could not be reached.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Created<RepositoryResponse>, ValidationProblem>> RegisterAsync(
        RepositoryDefinition definition,
        RepositoryService repositories,
        CancellationToken cancellationToken)
    {
        var result = await repositories.RegisterAsync(definition, cancellationToken);
        return result.Repository is { } repository
            ? TypedResults.Created($"/api/repositories/{repository.Id}", RepositoryResponse.From(repository))
            : TypedResults.ValidationProblem(result.Errors);
    }

    private static async Task<Results<NoContent, NotFound, Conflict<string>>> RemoveAsync(
        Guid id,
        RepositoryService repositories,
        CancellationToken cancellationToken) =>
        await repositories.RemoveAsync(id, cancellationToken) switch
        {
            RemovalResult.Removed => TypedResults.NoContent(),
            RemovalResult.HasSessions => TypedResults.Conflict("Delete the repository's sessions first."),
            _ => TypedResults.NotFound(),
        };
}
