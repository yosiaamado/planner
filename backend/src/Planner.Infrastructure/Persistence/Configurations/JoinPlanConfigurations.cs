using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence.Configurations;

internal sealed class JoinPlanConfiguration : IEntityTypeConfiguration<JoinPlan>
{
    public void Configure(EntityTypeBuilder<JoinPlan> builder)
    {
        builder.ToTable("join_plans", t => t.HasCheckConstraint("ck_join_plans_target_positive", "target > 0"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Nama).HasMaxLength(60).IsRequired();
        builder.Property(p => p.Emoji).HasMaxLength(16);
        builder.Property(p => p.Warna).HasMaxLength(7);
        builder.HasIndex(p => p.OwnerUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class JoinPlanMemberConfiguration : IEntityTypeConfiguration<JoinPlanMember>
{
    public void Configure(EntityTypeBuilder<JoinPlanMember> builder)
    {
        builder.ToTable("join_plan_members", t => t.HasCheckConstraint(
            "ck_join_plan_members_left_at", "(status = 'aktif') = (left_at is null)"));
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.HasIndex(m => new { m.JoinPlanId, m.UserId }).IsUnique().HasFilter("status = 'aktif'");
        builder.HasIndex(m => new { m.UserId, m.Status });
        builder.HasOne<JoinPlan>().WithMany().HasForeignKey(m => m.JoinPlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class JoinPlanInviteConfiguration : IEntityTypeConfiguration<JoinPlanInvite>
{
    public void Configure(EntityTypeBuilder<JoinPlanInvite> builder)
    {
        builder.ToTable("join_plan_invites");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Kode).HasMaxLength(6).IsFixedLength().IsRequired();
        builder.HasIndex(i => i.Kode).IsUnique().HasFilter("revoked_at is null");
        builder.HasIndex(i => i.JoinPlanId);
        builder.HasOne<JoinPlan>().WithMany().HasForeignKey(i => i.JoinPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class JoinPlanInvitedEmailConfiguration : IEntityTypeConfiguration<JoinPlanInvitedEmail>
{
    public void Configure(EntityTypeBuilder<JoinPlanInvitedEmail> builder)
    {
        builder.ToTable("join_plan_invited_emails");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Email).HasMaxLength(254).IsRequired();
        builder.HasIndex(e => new { e.JoinPlanId, e.Email }).IsUnique();
        builder.HasOne<JoinPlan>().WithMany().HasForeignKey(e => e.JoinPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class JoinPlanEntryConfiguration: IEntityTypeConfiguration<JoinPlanEntry>
{
    public void Configure(EntityTypeBuilder<JoinPlanEntry> builder)
    {
        builder.ToTable("join_plan_entries", t =>
        {
            t.HasCheckConstraint("ck_join_plan_entries_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_join_plan_entries_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan_anggaran"));
            t.HasCheckConstraint("ck_join_plan_entries_idempotency", "sistem or idempotency_key is not null");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Keterangan).HasMaxLength(200);
        builder.HasIndex(e => new { e.UserId, e.IdempotencyKey }).IsUnique();
        builder.HasIndex(e => new { e.JoinPlanId, e.CreatedAt });
        builder.HasIndex(e => e.MemberId);
        builder.HasIndex(e => new { e.UserId, e.Tanggal });
        builder.BelongsToUser();
        builder.HasOne<JoinPlan>().WithMany().HasForeignKey(e => e.JoinPlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<JoinPlanMember>().WithMany().HasForeignKey(e => e.MemberId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Tipe).HasMaxLength(24);
        builder.Property(n => n.Judul).HasMaxLength(120).IsRequired();
        builder.Property(n => n.Pesan).HasMaxLength(400).IsRequired();
        builder.HasIndex(n => new { n.UserId, n.ReadAt, n.CreatedAt }).IsDescending(false, false, true);
        builder.BelongsToUser();
        builder.HasOne<JoinPlan>().WithMany().HasForeignKey(n => n.JoinPlanId).OnDelete(DeleteBehavior.SetNull);
    }
}
