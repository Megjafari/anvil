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
        var cloneUrl = await CloneUrlOfAsync(repositoryId, cancellationToken);
        if (cloneUrl is null)
        {
            return null;
        }

        var session = Session.Create(repositoryId, time);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        await LaunchAsync(session, cloneUrl, cancellationToken);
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
            var cloneUrl = await CloneUrlOfAsync(session.RepositoryId, cancellationToken)
                ?? throw new InvalidOperationException($"Session {id} belongs to a repository that no longer exists.");
            session.Restart();
            await db.SaveChangesAsync(cancellationToken);
            await LaunchAsync(session, cloneUrl, cancellationToken);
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

    private Task<string?> CloneUrlOfAsync(Guid repositoryId, CancellationToken cancellationToken) =>
        db.Repositories
            .Where(repository => repository.Id == repositoryId)
            .Select(repository => repository.CloneUrl)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task LaunchAsync(Session session, string cloneUrl, CancellationToken cancellationToken)
    {
        try
        {
            await runner.StartSessionAsync(session.Id, cloneUrl, cancellationToken);
            session.MarkRunning();
        }
        catch (SessionStartFailedException exception)
        {
            logger.LogWarning("Session {SessionId} failed to start: {Reason}", session.Id, exception.Message);
            session.Fail(exception.Message, time);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "The runner could not start session {SessionId}", session.Id);
            session.Fail("The runner could not start the session.", time);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
