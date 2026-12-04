using Anvil.Api.Repositories;
using Anvil.Api.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Persistence;

public sealed class AnvilDbContext(DbContextOptions<AnvilDbContext> options) : DbContext(options)
{
    public DbSet<Repository> Repositories => Set<Repository>();

    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnvilDbContext).Assembly);
}
