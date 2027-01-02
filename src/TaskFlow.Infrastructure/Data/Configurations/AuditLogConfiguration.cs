using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Data.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.ActorName)
            .IsRequired()
            .HasMaxLength(AuditLog.MaxActorNameLength);

        builder.Property(a => a.ActorEmail)
            .IsRequired()
            .HasMaxLength(AuditLog.MaxActorEmailLength);

        builder.Property(a => a.Action)
            .IsRequired()
            .HasMaxLength(AuditLog.MaxActionLength);

        builder.Property(a => a.TargetType)
            .IsRequired()
            .HasMaxLength(AuditLog.MaxTargetTypeLength);

        builder.Property(a => a.TargetLabel)
            .HasMaxLength(AuditLog.MaxTargetLabelLength);

        builder.Property(a => a.Details)
            .HasMaxLength(AuditLog.MaxDetailsLength);

        // Preserve audit history even after an actor's account is permanently deleted.
        builder.HasOne(a => a.Actor)
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => a.Action);
        builder.HasIndex(a => new { a.TargetType, a.TargetId });
        builder.HasIndex(a => a.ActorUserId);
    }
}
