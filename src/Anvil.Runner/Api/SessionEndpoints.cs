using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Anvil.Runner.Api;

public static class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionEndpoints(this RouteGroupBuilder sessions)
    {
        sessions.MapGet("/", ListSessionsAsync);
        sessions.MapGet("/{id}", GetSessionAsync);
        sessions.MapGet("/{id}/diff", GetDiffAsync);
        sessions.MapPost("/{id}/files", ChangeFilesAsync);
        sessions.MapPost("/{id}/commit", CommitAsync);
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

    private static async Task<Results<Ok<GitResult>, NotFound, ValidationProblem>> ChangeFilesAsync(
        SessionId id,
        FilesRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (request is not { Action: { } action, Paths: { Count: > 0 and <= WorkspaceGit.MaximumPaths } paths }
            || !paths.All(WorkspaceGit.IsValidPath))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(FilesRequest.Paths)] = [$"An action and 1 to {WorkspaceGit.MaximumPaths} relative paths inside the repository are required."],
            });
        }

        return await runtime.ChangeFilesAsync(id, action, paths, cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<GitResult>, NotFound, ValidationProblem>> CommitAsync(
        SessionId id,
        CommitRequest request,
        ISessionRuntime runtime,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > WorkspaceGit.MessageMaxLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(CommitRequest.Message)] = [$"A commit message is required and at most {WorkspaceGit.MessageMaxLength} characters."],
            });
        }

        return await runtime.CommitAsync(id, request.Message.Trim(), cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<PushResult>, NotFound>> PushAsync(
        SessionId id,
        ISessionRuntime runtime,
        CancellationToken cancellationToken) =>
        await runtime.PushAsync(id, cancellationToken) is { } result ? TypedResults.Ok(result) : TypedResults.NotFound();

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
        IOptions<SessionContainerOptions> options,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (!RepositoryUrl.TryParse(request.CloneUrl, out var repository))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartSessionRequest.CloneUrl)] = ["Clone URL must be an https URL without credentials."],
            });
        }

        if (!IsValidCommand(request.BuildCommand) || !IsValidCommand(request.TestCommand))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartSessionRequest.BuildCommand)] =
                    [$"A command is one line of at most {WorkspaceRuns.CommandMaxLength} characters."],
            });
        }

        if (request.Limits is { IsValid: false })
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(StartSessionRequest.Limits)] = ["A session gets at least a quarter CPU, 512 MiB of memory and 1 GiB of Docker disk."],
            });
        }

        if (options.Value.ImageFor(request.Toolchain) is not { } image)
        {
            return TypedResults.Problem(
                $"This runner has no image for the {request.Toolchain} toolchain.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "The toolchain is not available.");
        }

        try
        {
            var session = await runtime.StartAsync(id, repository, image, request.Limits ?? SessionLimits.Default, cancellationToken);
            try
            {
                await runtime.WriteRunCommandsAsync(id, request.BuildCommand, request.TestCommand, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The session works without them: Claude's run tools then say there is no command.
                loggers.CreateLogger("Anvil.Runner.Sessions").LogWarning(exception, "Could not write the run commands to session {Id}", id);
            }

            return TypedResults.Ok(SessionResponse.From(session));
        }
        catch (ImageUnavailableException exception)
        {
            return TypedResults.Problem(
                exception.Message,
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "The session image is not available.");
        }
        catch (CheckoutFailedException exception)
        {
            return TypedResults.Problem(
                exception.Message,
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "The repository could not be checked out.");
        }
    }

    private static bool IsValidCommand(string? command) =>
        command is null || WorkspaceRuns.IsValidText(command, WorkspaceRuns.CommandMaxLength);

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
