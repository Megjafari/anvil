namespace Anvil.Api.Sessions;

public sealed partial class OrphanedContainerReport(ILogger<OrphanedContainerReport> logger)
{
    private readonly HashSet<Guid> _reported = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<Guid> Report(IEnumerable<Guid> sessionIds)
    {
        List<Guid> reported;
        lock (_gate)
        {
            reported = [.. sessionIds.Where(_reported.Add)];
        }

        foreach (var sessionId in reported)
        {
            LogOrphanedContainer(sessionId);
        }

        return reported;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The runner has a container for session {SessionId}, which Anvil does not know. It is left as it is; remove it on the Server page if it is not needed")]
    private partial void LogOrphanedContainer(Guid sessionId);
}
