using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Data.Configurations;

public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.Priority)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Team-scoped access paths and board column ordering.
        builder.HasIndex(t => new { t.TeamId, t.AssignedToUserId, t.Status });
        builder.HasIndex(t => new { t.TeamId, t.CreatedByUserId });

        builder.Property(t => t.Position).HasDefaultValue(0);
        builder.HasIndex(t => new { t.TeamId, t.Status, t.Position });

        builder.HasIndex(t => new { t.TeamId, t.DueDate })
            .HasFilter("due_date IS NOT NULL AND status <> 'Done'")
            .HasDatabaseName("ix_tasks_team_due_date_open");
        builder.HasIndex(t => t.DueDate)
            .HasFilter("due_date IS NOT NULL AND status <> 'Done'")
            .HasDatabaseName("ix_tasks_due_date_open");

        builder.HasMany(t => t.Comments)
            .WithOne(t => t.Task)
            .HasForeignKey(t => t.TaskId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
