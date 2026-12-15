using Anvil.Api.Repositories;
using Anvil.Api.Reviews;
using Anvil.Api.Sessions;
using Anvil.Api.Settings;
using Microsoft.EntityFrameworkCore;

namespace Anvil.Api.Persistence;

public sealed class AnvilDbContext(DbContextOptions<AnvilDbContext> options) : DbContext(options)
{
    public DbSet<Repository> Repositories => Set<Repository>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<ReviewComment> ReviewComments => Set<ReviewComment>();

    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnvilDbContext).Assembly);
}
