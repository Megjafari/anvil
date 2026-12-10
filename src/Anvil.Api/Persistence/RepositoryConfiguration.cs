using Anvil.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Anvil.Api.Persistence;

internal sealed class RepositoryConfiguration : IEntityTypeConfiguration<Repository>
{
    public void Configure(EntityTypeBuilder<Repository> builder)
    {
        builder.ToTable("repositories");
        builder.HasKey(repository => repository.Id);
        builder.Property(repository => repository.Name).HasMaxLength(Repository.NameMaxLength).IsRequired();
        builder.Property(repository => repository.CloneUrl).HasMaxLength(Repository.CloneUrlMaxLength).IsRequired();
        builder.Property(repository => repository.Toolchain)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(Toolchain.None)
            .HasSentinel(Toolchain.None);
        builder.HasIndex(repository => repository.Name).IsUnique();
    }
}
