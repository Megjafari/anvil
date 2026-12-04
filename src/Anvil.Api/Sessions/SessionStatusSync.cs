using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Sessions;

public sealed class SessionStatusSync(AnvilDbContext db, IRunnerClient runner, SessionEvents events, TimeProvider time)
{
    public async Task<int> SyncAsync(CancellationToken cancellationToken)
    {
        var running = await db.Sessions
            .Where(session => session.State == SessionState.Running)
            .ToListAsync(cancellationToken);
        if (running.Count == 0)
        {
            return 0;
        }

        var containers = (await runner.ListSessionsAsync(cancellationToken))
            .Where(container => container.SessionId is not null)
            .ToDictionary(container => container.SessionId.GetValueOrDefault());
        var changed = running.Where(session => Apply(session, containers.GetValueOrDefault(session.Id))).ToList();

        await db.SaveChangesAsync(cancellationToken);
        foreach (var session in changed)
        {
            await events.ChangedAsync(session, cancellationToken);
        }

        return changed.Count;
    }

    private bool Apply(Session session, RunnerSession? container)
    {
        if (container is { IsRunning: true })
        {
            return session.ObserveActivity(container.ParsedActivity, time);
        }

        session.Stop(time);
        return true;
    }
}
