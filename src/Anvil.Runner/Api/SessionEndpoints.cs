using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public static class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapGet("/", ListSessionsAsync);
        sessions.MapGet("/{id}", GetSessionAsync);
        sessions.MapGet("/{id}/diff", GetDiffAsync);
        sessions.MapPost("/{id}/push", PushAsync);
        sessions.MapPost("/{id}/input", SendInputAsync);
        sessions.MapPut("/{id}", StartSessionAsync);
        sessions.MapPost("/{id}/stop", StopSessionAsync);
        sessions.MapDelete("/{id}", DeleteSessionAsync);

        return sessions;
    }

    private static async Task<Ok<List<SessionResponse>>> ListSessionsAsync(
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        var sessions = await runtime.ListAsync(cancellationToken);
        return TypedResults.Ok(sessions.Select(SessionResponse.From).ToList());
    }

    private static async Task<Results<Ok<SessionResponse>, NotFound>> GetSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.FindAsync(id, cancellationToken) is { } session
            ? TypedResults.Ok(SessionResponse.From(session))
            : TypedResults.NotFound();

    private static async Task<Results<Ok<SessionDiff>, NotFound>> GetDiffAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.DiffAsync(id, cancellationToken) is { } diff ? TypedResults.Ok(diff) : TypedResults.NotFound();

    private static async Task<Results<Ok<PushResult>, NotFound, ValidationProblem>> PushAsync(
        SessionId id,
        PushRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > WorkspacePush.MessageMaxLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(PushRequest.Message)] = [$"A commit message is required and at most {WorkspacePush.MessageMaxLength} characters."],
            });
        }

        return await runtime.CommitAndPushAsync(id, request.Message.Trim(), cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> SendInputAsync(
        SessionId id,
        InputRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > WorkspaceInput.TextMaxLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(InputRequest.Text)] = [$"Text is required and at most {WorkspaceInput.TextMaxLength} characters."],
            });
        }

        return await runtime.SendInputAsync(id, request.Text.Trim(), cancellationToken) switch
        {
            null => TypedResults.NotFound(),
            true => TypedResults.NoContent(),
            false => TypedResults.Problem("tmux did not take the text.", statusCode: StatusCodes.Status422UnprocessableEntity),
        };
    }

    private static async Task<Results<Ok<SessionResponse>, ValidationProblem, ProblemHttpResult>> StartSessionAsync(
        SessionId id,
        StartSessionRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (!RepositoryUrl.TryParse(request.CloneUrl, out var repository))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartSessionRequest.CloneUrl)] = ["Clone URL must be an https URL without credentials."],
            });
        }

        try
        {
            return TypedResults.Ok(SessionResponse.From(await runtime.StartAsync(id, repository, cancellationToken)));
        }
        catch (CheckoutFailedException exception)
        {
            return TypedResults.Problem(
                exception.Message,
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "The repository could not be checked out.");
        }
    }

    private static async Task<Results<NoContent, NotFound>> StopSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.StopAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> DeleteSessionAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
}
