using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tracker.Data.Models;

namespace Tracker.Data.Configurations;

internal sealed class UserPhotoConfiguration : IEntityTypeConfiguration<UserPhoto>
{
    public void Configure(EntityTypeBuilder<UserPhoto> entity)
    {
        entity.ToTable("user_photos", "bugtracker", table =>
        {
            table.HasCheckConstraint("user_photos_bytes_check", "octet_length(bytes) BETWEEN 1 AND 3145728");
            table.HasCheckConstraint("user_photos_content_type_check", "content_type IN ('image/png', 'image/jpeg')");
        });
        entity.HasKey(p => p.UserId).HasName("user_photos_pkey");
        entity.Property(p => p.UserId).HasColumnName("user_id");
        entity.Property(p => p.Bytes).HasColumnName("bytes");
        entity.Property(p => p.ContentType).HasColumnName("content_type");
        entity.HasOne<User>().WithOne(u => u.Photo).HasForeignKey<UserPhoto>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("user_photos_user_id_fkey");
    }
}