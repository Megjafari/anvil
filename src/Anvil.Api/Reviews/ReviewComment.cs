namespace Anvil.Api.Reviews;

// A comment on a session's changes: on a line, on a file, or, without a path, on the whole. It is a draft until it is
// sent to Claude with the others.
public sealed class ReviewComment
{
    public const int TextMaxLength = 2000;
    public const int PathMaxLength = 500;
    public const int CodeMaxLength = 300;

    private ReviewComment(Guid id, Guid sessionId, string text, DateTimeOffset createdAt)
    {
        Id = id;
        SessionId = sessionId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public string? Path { get; private set; }

    // In the new file, or in the old one for a removed line.
    public int? Line { get; private set; }

    public bool IsRemovedLine { get; private set; }

    // The line as the diff showed it, so Claude knows which one is meant even after the file changed.
    public string? Code { get; private set; }

    public string Text { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static ReviewComment Create(Guid sessionId, ReviewTarget target, string text, TimeProvider time) =>
        new(Guid.CreateVersion7(), sessionId, text, time.GetUtcNow())
        {
            Path = target.Path,
            Line = target.Line,
            IsRemovedLine = target.IsRemovedLine,
            Code = target.Code,
        };

    public void MarkSent(DateTimeOffset sentAt) => SentAt = sentAt;
}

public sealed record ReviewTarget(string? Path, int? Line, bool IsRemovedLine, string? Code)
{
    public static ReviewTarget Whole { get; } = new(null, null, false, null);
}
