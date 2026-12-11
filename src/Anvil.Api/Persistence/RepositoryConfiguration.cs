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
        builder.Property(repository => repository.BuildCommand).HasMaxLength(Repository.CommandMaxLength);
        builder.Property(repository => repository.TestCommand).HasMaxLength(Repository.CommandMaxLength);
        builder.HasIndex(repository => repository.Name).IsUnique();
    }
}
