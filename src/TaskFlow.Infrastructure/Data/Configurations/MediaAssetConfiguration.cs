using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Data.Configurations;

public class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Kind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(m => m.ProcessingStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(m => m.OriginalFileName)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(m => m.MimeType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(m => m.StorageKey)
            .HasMaxLength(500);

        builder.Property(m => m.ThumbStorageKey)
            .HasMaxLength(500);

        builder.Property(m => m.Sha256)
            .HasMaxLength(64);

        builder.Property(m => m.PendingTempPath)
            .HasMaxLength(500);

        builder.Property(m => m.FailureReason)
            .HasMaxLength(500);

        builder.HasIndex(m => m.TaskId);
        builder.HasIndex(m => m.UserId);
        builder.HasIndex(m => m.Sha256);
        builder.HasIndex(m => new { m.ProcessingStatus, m.CreatedAt });

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(m => m.Task)
            .WithMany(t => t.Attachments)
            .HasForeignKey(m => m.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.UploadedByUser)
            .WithMany()
            .HasForeignKey(m => m.UploadedByUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
