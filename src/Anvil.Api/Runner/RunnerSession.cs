using Anvil.Api.Sessions;

namespace Anvil.Api.Runner;

public sealed record RunnerSession(string Id, string State, string? Activity, string? Title = null, DateTimeOffset? CreatedAt = null)
{
    public Guid? SessionId => Guid.TryParse(Id, out var id) ? id : null;

    public bool IsRunning => State == "Running";

    public SessionActivity? ParsedActivity =>
        Enum.GetValues<SessionActivity>()
            .Where(activity => activity.ToString() == Activity)
            .Cast<SessionActivity?>()
            .FirstOrDefault();
}
