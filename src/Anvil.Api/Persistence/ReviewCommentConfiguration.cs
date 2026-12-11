using Anvil.Api.Reviews;
using Anvil.Api.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Anvil.Api.Persistence;

internal sealed class ReviewCommentConfiguration : IEntityTypeConfiguration<ReviewComment>
{
    public void Configure(EntityTypeBuilder<ReviewComment> builder)
    {
        builder.ToTable("review_comments");
        builder.HasKey(comment => comment.Id);
        builder.Property(comment => comment.Path).HasMaxLength(ReviewComment.PathMaxLength);
        builder.Property(comment => comment.Code).HasMaxLength(ReviewComment.CodeMaxLength);
        builder.Property(comment => comment.Text).HasMaxLength(ReviewComment.TextMaxLength);
        builder.HasOne<Session>()
            .WithMany()
            .HasForeignKey(comment => comment.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(comment => new { comment.SessionId, comment.CreatedAt });
    }
}
