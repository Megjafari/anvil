using Anvil.Api.Repositories;
using Anvil.Api.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Anvil.Api.Persistence;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.HasKey(session => session.Id);
        builder.Property(session => session.State).HasConversion<string>().HasMaxLength(20);
        builder.Property(session => session.FailureReason).HasMaxLength(Session.FailureReasonMaxLength);
        builder.Property(session => session.Name).HasMaxLength(Session.NameMaxLength);
        builder.Property(session => session.Activity).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(session => session.IsRunning);
        builder.HasOne<Repository>()
            .WithMany()
            .HasForeignKey(session => session.RepositoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(session => session.State);
    }
}
