using Anvil.Api.Persistence;
using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Anvil.Api.Settings;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Sessions;

public sealed class SessionService(
    AnvilDbContext db,
    IRunnerClient runner,
    SessionLaunchQueue launches,
    SessionEvents events,
    TimeProvider time,
    ILogger<SessionService> logger)
{
    public async Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken) =>
        await db.Sessions.AsNoTracking().OrderByDescending(session => session.CreatedAt).ToListAsync(cancellationToken);

    public Task<Session?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Sessions.AsNoTracking().SingleOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<string?> FindCloneUrlAsync(Guid id, CancellationToken cancellationToken) =>
        db.Sessions
            .Where(session => session.Id == id)
            .Join(db.Repositories, session => session.RepositoryId, repository => repository.Id, (_, repository) => repository.CloneUrl)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Session?> StartNewAsync(Guid repositoryId, CancellationToken cancellationToken)
    {
        if (!await db.Repositories.AnyAsync(repository => repository.Id == repositoryId, cancellationToken))
        {
            return null;
        }

        var session = Session.Create(repositoryId, time);
        db.Sessions.Add(session);
        await SaveAndPublishAsync(session, cancellationToken);
        launches.Enqueue(session.Id);
        return session;
    }

    public async Task<Session?> RestartAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await TrackedAsync(id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        if (session.State is SessionState.Stopped or SessionState.Failed)
        {
            session.Restart();
            await SaveAndPublishAsync(session, cancellationToken);
            launches.Enqueue(session.Id);
        }

        return session;
    }

    public async Task<Session?> StopAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await TrackedAsync(id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        await runner.StopSessionAsync(id, cancellationToken);
        session.Stop(time);
        await SaveAndPublishAsync(session, cancellationToken);
        return session;
    }

    public async Task<Session?> RenameAsync(Guid id, string? name, CancellationToken cancellationToken)
    {
        var session = await TrackedAsync(id, cancellationToken);
        if (session is null)
        {
            return null;
        }

        session.Rename(name);
        await SaveAndPublishAsync(session, cancellationToken);
        return session;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await TrackedAsync(id, cancellationToken);
        if (session is null)
        {
            return false;
        }

        await runner.DeleteSessionAsync(id, cancellationToken);
        db.Sessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        await events.DeletedAsync(id, cancellationToken);
        return true;
    }

    public async Task LaunchAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await TrackedAsync(id, cancellationToken);
        if (session is not { State: SessionState.Starting })
        {
            return;
        }

        var repository = await db.Repositories
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == session.RepositoryId, cancellationToken);
        var failure = await StartOnRunnerAsync(session.Id, repository, cancellationToken);

        if (!await IsStillStartingAsync(session, cancellationToken))
        {
            await CleanUpAbandonedLaunchAsync(session, cancellationToken);
            return;
        }

        if (failure is null)
        {
            session.MarkRunning();
        }
        else
        {
            session.Fail(failure, time);
        }

        await SaveAndPublishAsync(session, cancellationToken);
    }

    private async Task<string?> StartOnRunnerAsync(Guid id, Repository repository, CancellationToken cancellationToken)
    {
        try
        {
            await runner.StartSessionAsync(
                id,
                repository.CloneUrl,
                repository.Toolchain,
                repository.BuildCommand,
                repository.TestCommand,
                await db.ReadAsync<SessionLimitSettings>(SessionLimitSettings.Key, cancellationToken) ?? SessionLimitSettings.RunnerDefaults,
                cancellationToken);
            return null;
        }
        catch (SessionStartFailedException exception)
        {
            logger.LogWarning("Session {SessionId} failed to start: {Reason}", id, exception.Message);
            return exception.Message;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "The runner could not start session {SessionId}", id);
            return "The runner could not start the session.";
        }
    }

    private async Task<bool> IsStillStartingAsync(Session session, CancellationToken cancellationToken)
    {
        var entry = db.Entry(session);
        await entry.ReloadAsync(cancellationToken);
        return entry.State != EntityState.Detached && session.State == SessionState.Starting;
    }

    private async Task CleanUpAbandonedLaunchAsync(Session session, CancellationToken cancellationToken)
    {
        logger.LogInformation("Session {SessionId} was stopped or deleted while it started", session.Id);
        if (db.Entry(session).State == EntityState.Detached)
        {
            await runner.DeleteSessionAsync(session.Id, cancellationToken);
        }
        else
        {
            await runner.StopSessionAsync(session.Id, cancellationToken);
        }
    }

    private Task<Session?> TrackedAsync(Guid id, CancellationToken cancellationToken) =>
        db.Sessions.SingleOrDefaultAsync(session => session.Id == id, cancellationToken);

    private async Task SaveAndPublishAsync(Session session, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        await events.ChangedAsync(session, cancellationToken);
    }
}
