using Anvil.Api.Persistence;
using Anvil.Api.Runner;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Sessions;

public sealed class SessionService(
    AnvilDbContext db,
    IRunnerClient runner,
    TimeProvider time,
    ILogger<SessionService> logger)
{
    public async Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken) =>
        await db.Sessions.AsNoTracking().OrderByDescending(session => session.CreatedAt).ToListAsync(cancellationToken);

    public Task<Session?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Sessions.AsNoTracking().SingleOrDefaultAsync(session => session.Id == id, cancellationToken);

    public async Task<Session?> StartNewAsync(Guid repositoryId, CancellationToken cancellationToken)
    {
        if (!await db.Repositories.AnyAsync(repository => repository.Id == repositoryId, cancellationToken))
        {
            return null;
        }

        var session = Session.Create(repositoryId, time);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        await LaunchAsync(session, cancellationToken);
        return session;
    }

    public async Task<Session?> RestartAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await db.Sessions.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        if (session.State is SessionState.Stopped or SessionState.Failed)
        {
            session.Restart();
            await db.SaveChangesAsync(cancellationToken);
            await LaunchAsync(session, cancellationToken);
        }

        return session;
    }

    public async Task<Session?> StopAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await db.Sessions.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        await runner.StopSessionAsync(id, cancellationToken);
        session.Stop(time);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await db.Sessions.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (session is null)
        {
            return false;
        }

        await runner.DeleteSessionAsync(id, cancellationToken);
        db.Sessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task LaunchAsync(Session session, CancellationToken cancellationToken)
    {
        try
        {
            await runner.StartSessionAsync(session.Id, cancellationToken);
            session.MarkRunning();
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "The runner could not start session {SessionId}", session.Id);
            session.Fail("The runner could not start the session.", time);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
