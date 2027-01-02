using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Data.Configurations;

public class TaskActivityConfiguration : IEntityTypeConfiguration<TaskActivity>
{
    public void Configure(EntityTypeBuilder<TaskActivity> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.ActorName)
            .IsRequired()
            .HasMaxLength(TaskActivity.MaxActorNameLength);

        builder.Property(a => a.Action)
            .IsRequired()
            .HasMaxLength(TaskActivity.MaxActionLength);

        builder.Property(a => a.FromValue)
            .HasMaxLength(TaskActivity.MaxValueLength);

        builder.Property(a => a.ToValue)
            .HasMaxLength(TaskActivity.MaxValueLength);

        builder.HasOne(a => a.Task)
            .WithMany(t => t.Activities)
            .HasForeignKey(a => a.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        // Preserve task history even after the actor's user account is deleted.
        builder.HasOne(a => a.Actor)
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => new { a.TaskId, a.CreatedAt });
    }
}
