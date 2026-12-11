namespace Anvil.Api.Sessions;

public sealed record SessionResponse(
    Guid Id,
    Guid RepositoryId,
    string? Name,
    SessionState State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt,
    string? FailureReason,
    SessionActivity? Activity,
    DateTimeOffset? ActivityChangedAt)
{
    public static SessionResponse From(Session session) => new(
        session.Id,
        session.RepositoryId,
        session.Name,
        session.State,
        session.CreatedAt,
        session.EndedAt,
        session.FailureReason,
        session.Activity,
        session.ActivityChangedAt);
}
