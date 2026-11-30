using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence.Configurations;

internal static class ConfigurationExtensions
{
    public static string FirstDayCheck(string column) => $"extract(day from {column}) = 1";

    public static void BelongsToUser<T>(this EntityTypeBuilder<T> builder)
        where T : class, IUserOwned =>
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(254).IsRequired();
        builder.Property(u => u.EmailNormalized).HasMaxLength(254).IsRequired();
        builder.Property(u => u.Name).HasMaxLength(100).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired();
        builder.HasIndex(u => u.EmailNormalized).IsUnique();
    }
}

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.TokenHash).HasColumnType("bytea").IsRequired();
        builder.Property(s => s.UserAgent).HasMaxLength(512).IsRequired();
        builder.Property(s => s.IpTerakhir).HasMaxLength(64).IsRequired();
        builder.HasIndex(s => s.TokenHash).IsUnique();
        builder.HasIndex(s => s.UserId).HasFilter("revoked_at is null");
        builder.BelongsToUser();
    }
}

internal sealed class LoginFailureConfiguration : IEntityTypeConfiguration<LoginFailure>
{
    public void Configure(EntityTypeBuilder<LoginFailure> builder)
    {
        builder.ToTable("login_failures");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.EmailNormalized).HasMaxLength(254).IsRequired();
        builder.Property(f => f.Ip).HasMaxLength(64).IsRequired();
        builder.HasIndex(f => new { f.EmailNormalized, f.CreatedAt });
        builder.HasIndex(f => new { f.Ip, f.CreatedAt });
    }
}
