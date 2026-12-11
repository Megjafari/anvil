using Anvil.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Repositories;

public sealed class RepositoryService(AnvilDbContext db, TimeProvider time)
{
    public async Task<IReadOnlyList<Repository>> ListAsync(CancellationToken cancellationToken) =>
        await db.Repositories.AsNoTracking().OrderBy(repository => repository.Name).ToListAsync(cancellationToken);

    public Task<Repository?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Repositories.AsNoTracking().SingleOrDefaultAsync(repository => repository.Id == id, cancellationToken);

    public async Task<RegistrationResult> RegisterAsync(RepositoryDefinition definition, CancellationToken cancellationToken)
    {
        var errors = definition.Validate();
        if (errors.Count > 0)
        {
            return RegistrationResult.Invalid(errors);
        }

        var repository = Repository.Register(definition, time);
        if (await db.Repositories.AnyAsync(existing => existing.Name == repository.Name, cancellationToken))
        {
            return RegistrationResult.Invalid(new Dictionary<string, string[]>
            {
                [nameof(RepositoryDefinition.Name)] = ["A repository with this name already exists."],
            });
        }

        db.Repositories.Add(repository);
        await db.SaveChangesAsync(cancellationToken);
        return RegistrationResult.Registered(repository);
    }

    public async Task<RegistrationResult?> UpdateAsync(Guid id, RepositoryChanges changes, CancellationToken cancellationToken)
    {
        var repository = await db.Repositories.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (repository is null)
        {
            return null;
        }

        var errors = changes.Validate();
        if (errors.Count > 0)
        {
            return RegistrationResult.Invalid(errors);
        }

        var name = changes.Name?.Trim();
        if (name is not null && await db.Repositories.AnyAsync(other => other.Id != id && other.Name == name, cancellationToken))
        {
            return RegistrationResult.Invalid(new Dictionary<string, string[]>
            {
                [nameof(RepositoryChanges.Name)] = ["A repository with this name already exists."],
            });
        }

        repository.Apply(changes);
        await db.SaveChangesAsync(cancellationToken);
        return RegistrationResult.Registered(repository);
    }

    public async Task<RemovalResult> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var repository = await db.Repositories.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (repository is null)
        {
            return RemovalResult.NotFound;
        }

        if (await db.Sessions.AnyAsync(session => session.RepositoryId == id, cancellationToken))
        {
            return RemovalResult.HasSessions;
        }

        db.Repositories.Remove(repository);
        await db.SaveChangesAsync(cancellationToken);
        return RemovalResult.Removed;
    }
}
