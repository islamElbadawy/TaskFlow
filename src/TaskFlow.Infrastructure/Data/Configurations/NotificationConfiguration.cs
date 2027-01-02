using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Data.Configurations;

public class NotificationConfiguration: IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Message)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(n => n.Type)
            .HasConversion<string>()
            .HasMaxLength(20);

        // "My unread notifications" and newest-first feed ordering.
        builder.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_notifications_user_is_read_created_at");

        builder.HasIndex(n => new { n.UserId, n.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_notifications_user_created_at");

        builder.HasOne(n => n.User)
            .WithMany(u => u.Notifications)
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Deleting a task keeps its notifications (history) but clears the link to it.
        builder.HasOne<TaskItem>()
            .WithMany()
            .HasForeignKey(n => n.RelatedTaskId)
            .OnDelete(DeleteBehavior.SetNull);

        // Deleting a team keeps its notifications (history) but clears the link to it.
        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(n => n.RelatedTeamId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}