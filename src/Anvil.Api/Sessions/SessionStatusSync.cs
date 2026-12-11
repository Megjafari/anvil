using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Sessions;

public sealed class SessionStatusSync(
    AnvilDbContext db,
    IRunnerClient runner,
    SessionEvents events,
    OrphanedContainerReport orphans,
    TimeProvider time)
{
    public async Task<int> SyncAsync(CancellationToken cancellationToken)
    {
        var listedAt = time.GetUtcNow();
        var containers = (await runner.ListSessionsAsync(cancellationToken))
            .Where(container => container.SessionId is not null)
            .ToDictionary(container => container.SessionId.GetValueOrDefault());
        var containerIds = containers.Keys.ToList();
        var runningIds = containers.Values
            .Where(container => container.IsRunning)
            .Select(container => container.SessionId.GetValueOrDefault())
            .ToList();

        var sessions = await db.Sessions
            .Where(session => session.State == SessionState.Running
                || (session.State == SessionState.Stopped
                    && session.EndedAt < listedAt
                    && runningIds.Contains(session.Id)))
            .ToListAsync(cancellationToken);
        var changed = sessions.Where(session => Apply(session, containers.GetValueOrDefault(session.Id))).ToList();

        await db.SaveChangesAsync(cancellationToken);
        foreach (var session in changed)
        {
            await events.ChangedAsync(session, cancellationToken);
        }

        await ReportOrphansAsync(containerIds, cancellationToken);
        return changed.Count;
    }

    private bool Apply(Session session, RunnerSession? container)
    {
        if (container is { IsRunning: true })
        {
            var resumed = session.ResumeAfterRecovery();
            var observed = session.ObserveActivity(container.ParsedActivity, time);
            var named = session.ObserveTitle(container.Title);
            return resumed || observed || named;
        }

        session.Stop(time);
        return true;
    }

    private async Task ReportOrphansAsync(List<Guid> containerIds, CancellationToken cancellationToken)
    {
        if (containerIds.Count == 0)
        {
            return;
        }

        var known = await db.Sessions
            .Where(session => containerIds.Contains(session.Id))
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);
        orphans.Report(containerIds.Except(known));
    }
}
