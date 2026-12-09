using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tracker.Data.Models;

namespace Tracker.Data.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.HasKey(e => e.Id).HasName("users_pkey");

        entity.ToTable("users", "bugtracker");

        entity.HasIndex(e => e.NormalizedLogin, "users_normalized_login_key").IsUnique();

        entity.Property(e => e.Id)
            .HasDefaultValueSql("uuidv7()")
            .HasColumnName("id").Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
        entity.Property(e => e.DisplayName).HasColumnName("display_name").HasColumnType("bugtracker.nonempty");
        entity.Property(e => e.RegisteredAt).HasColumnName("registered_at").HasDefaultValueSql("now()");
        entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        entity.Property(e => e.Login).HasColumnName("login").HasColumnType("bugtracker.nonempty");
        entity.Property(e => e.NormalizedLogin)
            .HasComputedColumnSql("lower(btrim((login)::text))", true)
            .HasColumnName("normalized_login");
        entity.Property(e => e.PasswordHash)
            .HasColumnName("password_hash")
            .HasColumnType("bugtracker.nonempty")
            .IsConcurrencyToken();
    }
}