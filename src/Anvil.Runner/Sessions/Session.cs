namespace Anvil.Runner.Sessions;

public sealed record Session(
    SessionId Id,
    SessionState State,
    DateTimeOffset CreatedAt,
    SessionActivity? Activity = null,
    string? Title = null);
