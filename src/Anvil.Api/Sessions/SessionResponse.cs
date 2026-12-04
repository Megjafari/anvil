namespace Anvil.Api.Sessions;

public sealed record SessionResponse(
    Guid Id,
    Guid RepositoryId,
    SessionState State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt,
    string? FailureReason)
{
    public static SessionResponse From(Session session) => new(
        session.Id,
        session.RepositoryId,
        session.State,
        session.CreatedAt,
        session.EndedAt,
        session.FailureReason);
}
