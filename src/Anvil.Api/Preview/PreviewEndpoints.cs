using Anvil.Api.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Preview;

public sealed record ShowPreviewRequest(int? Port);

public sealed record PreviewResponse(string? Url, Guid? SessionId, int? Port);

public static class PreviewEndpoints
{
    public static RouteGroupBuilder MapPreviewEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/preview", Get);
        api.MapPut("/sessions/{id:guid}/preview", ShowAsync);
        api.MapDelete("/preview", Close);
        return api;
    }

    private static Ok<PreviewResponse> Get(SessionPreview preview, IOptions<PreviewOptions> options) =>
        TypedResults.Ok(Describe(preview, options.Value));

    private static async Task<Results<Ok<PreviewResponse>, NotFound, Conflict<string>, ValidationProblem>> ShowAsync(
        Guid id,
        ShowPreviewRequest request,
        SessionService sessions,
        SessionPreview preview,
        IOptions<PreviewOptions> options,
        CancellationToken cancellationToken)
    {
        if (request.Port is not { } port || port is < 1 or > 65535)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(ShowPreviewRequest.Port)] = ["Choose a port between 1 and 65535."],
            });
        }

        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        if (!session.IsRunning)
        {
            return TypedResults.Conflict("The session is not running.");
        }

        preview.Show(id, port);
        return TypedResults.Ok(Describe(preview, options.Value));
    }

    private static NoContent Close(SessionPreview preview)
    {
        preview.Close();
        return TypedResults.NoContent();
    }

    private static PreviewResponse Describe(SessionPreview preview, PreviewOptions options) =>
        preview.Target is { } target
            ? new PreviewResponse(options.Url, target.SessionId, target.Port)
            : new PreviewResponse(options.Url, null, null);
}
