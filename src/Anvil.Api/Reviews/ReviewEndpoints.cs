using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Reviews;

public sealed record AddReviewCommentRequest(string? Text, string? Path, int? Line, bool? IsRemovedLine, string? Code);

public sealed record SendReviewRequest(string? Text);

public sealed record ReviewCommentResponse(
    Guid Id,
    string? Path,
    int? Line,
    bool IsRemovedLine,
    string? Code,
    string Text,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt)
{
    public static ReviewCommentResponse From(ReviewComment comment) =>
        new(comment.Id, comment.Path, comment.Line, comment.IsRemovedLine, comment.Code, comment.Text, comment.CreatedAt, comment.SentAt);
}

public static class ReviewEndpoints
{
    public static RouteGroupBuilder MapReviewEndpoints(this RouteGroupBuilder api)
    {
        var review = api.MapGroup("/sessions/{id:guid}/review");

        review.MapGet("/", ListAsync);
        review.MapPost("/comments", AddAsync);
        review.MapDelete("/comments/{commentId:guid}", RemoveAsync);
        review.MapPost("/send", SendAsync);

        return api;
    }

    private static async Task<Results<Ok<List<ReviewCommentResponse>>, NotFound>> ListAsync(
        Guid id,
        SessionService sessions,
        AnvilDbContext db,
        CancellationToken cancellationToken) =>
        await sessions.FindAsync(id, cancellationToken) is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(await CommentsAsync(db, id, cancellationToken));

    private static async Task<Results<Ok<ReviewCommentResponse>, NotFound, ValidationProblem>> AddAsync(
        Guid id,
        AddReviewCommentRequest request,
        SessionService sessions,
        AnvilDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } problem)
        {
            return problem;
        }

        if (await sessions.FindAsync(id, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }

        // A long line is cut, since it only shows Claude which line is meant.
        var code = request.Path is null ? null : request.Code?[..Math.Min(request.Code.Length, ReviewComment.CodeMaxLength)];
        var target = new ReviewTarget(request.Path, request.Path is null ? null : request.Line, request.IsRemovedLine == true && request.Line is not null, code);
        var comment = ReviewComment.Create(id, target, request.Text!.Trim(), time);
        db.ReviewComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ReviewCommentResponse.From(comment));
    }

    private static async Task<Results<NoContent, NotFound, Conflict<string>>> RemoveAsync(
        Guid id,
        Guid commentId,
        AnvilDbContext db,
        CancellationToken cancellationToken)
    {
        var comment = await db.ReviewComments.SingleOrDefaultAsync(
            candidate => candidate.Id == commentId && candidate.SessionId == id,
            cancellationToken);
        if (comment is null)
        {
            return TypedResults.NotFound();
        }

        if (comment.SentAt is not null)
        {
            return TypedResults.Conflict("Claude already has this comment.");
        }

        db.ReviewComments.Remove(comment);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    // Sends the drafts and the overall text as one message, so Claude takes the review as a whole.
    private static async Task<Results<Ok<List<ReviewCommentResponse>>, NotFound, Conflict<string>, ValidationProblem, ProblemHttpResult>> SendAsync(
        Guid id,
        SendReviewRequest request,
        SessionService sessions,
        IRunnerClient runner,
        AnvilDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (request.Text is { Length: > ReviewComment.TextMaxLength })
        {
            return Invalid(nameof(SendReviewRequest.Text), $"At most {ReviewComment.TextMaxLength} characters.");
        }

        if (await sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return TypedResults.NotFound();
        }

        if (!session.IsRunning)
        {
            return TypedResults.Conflict("The session is not running.");
        }

        var drafts = await db.ReviewComments
            .Where(comment => comment.SessionId == id && comment.SentAt == null)
            .OrderBy(comment => comment.CreatedAt)
            .ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(request.Text))
        {
            var overall = ReviewComment.Create(id, ReviewTarget.Whole, request.Text.Trim(), time);
            db.ReviewComments.Add(overall);
            drafts.Add(overall);
        }

        if (drafts.Count == 0)
        {
            return Invalid(nameof(SendReviewRequest.Text), "Write a comment first.");
        }

        var message = ReviewMessage.Compose(drafts);
        if (message.Length > ReviewMessage.MaxLength)
        {
            return Invalid(nameof(SendReviewRequest.Text), "The review is too long for one message. Remove some comments and send them later.");
        }

        try
        {
            if (!await runner.SendInputAsync(id, message, cancellationToken))
            {
                return TypedResults.Conflict("The session is not running.");
            }
        }
        catch (HttpRequestException)
        {
            return TypedResults.Problem("The runner could not reach the session.", statusCode: StatusCodes.Status502BadGateway);
        }

        var sentAt = time.GetUtcNow();
        drafts.ForEach(comment => comment.MarkSent(sentAt));
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(await CommentsAsync(db, id, cancellationToken));
    }

    private static ValidationProblem? Validate(AddReviewCommentRequest request) =>
        string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > ReviewComment.TextMaxLength
            ? Invalid(nameof(AddReviewCommentRequest.Text), $"Write a comment of at most {ReviewComment.TextMaxLength} characters.")
            : request.Path is { } path && (path.Length is 0 or > ReviewComment.PathMaxLength || path.Any(char.IsControl))
                ? Invalid(nameof(AddReviewCommentRequest.Path), "Not a file in the changes.")
                : request.Line is < 1
                    ? Invalid(nameof(AddReviewCommentRequest.Line), "Lines start at 1.")
                    : null;

    private static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static async Task<List<ReviewCommentResponse>> CommentsAsync(AnvilDbContext db, Guid id, CancellationToken cancellationToken) =>
        [.. (await db.ReviewComments
            .Where(comment => comment.SessionId == id)
            .OrderBy(comment => comment.CreatedAt)
            .ToListAsync(cancellationToken))
            .Select(ReviewCommentResponse.From)];
}
