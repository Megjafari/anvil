using Anvil.Runner.Sessions;

namespace Anvil.Runner.Api;

public sealed record SessionResponse(string Id, string State, DateTimeOffset CreatedAt, string? Activity)
{
    public static SessionResponse From(Session session) =>
        new(session.Id.ToString(), session.State.ToString(), session.CreatedAt, session.Activity?.ToString());
}
