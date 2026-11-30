using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence.Configurations;

internal sealed class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ToTable("loans", t =>
        {
            t.HasCheckConstraint("ck_loans_tipe", "tipe in ('institusi','pribadi')");
            t.HasCheckConstraint("ck_loans_status", "status in ('rencana','aktif','lunas','batal')");
            t.HasCheckConstraint("ck_loans_bulan_cair_first_day", ConfigurationExtensions.FirstDayCheck("bulan_cair"));
            t.HasCheckConstraint("ck_loans_bulan_cicilan_first_day", ConfigurationExtensions.FirstDayCheck("bulan_cicilan_pertama"));
        });
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.SeedKey).HasMaxLength(100);
        builder.Property(l => l.Nama).HasMaxLength(80).IsRequired();
        builder.Property(l => l.Catatan).HasMaxLength(500);
        builder.Property(l => l.JadwalKembali)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JadwalJson.Serialize(v),
                s => JadwalJson.Deserialize(s),
                new ValueComparer<List<LoanRepayment>?>(
                    (a, b) => JadwalJson.AreEqual(a, b),
                    v => JadwalJson.Hash(v),
                    v => JadwalJson.Clone(v)));
        builder.HasIndex(l => new { l.UserId, l.SeedKey }).IsUnique().HasFilter("seed_key is not null");
        builder.HasIndex(l => l.PlatformCairId);
        builder.HasIndex(l => l.PlatformCicilanId);
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(l => l.PlatformCairId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Platform>().WithMany().HasForeignKey(l => l.PlatformCicilanId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ScenarioConfiguration : IEntityTypeConfiguration<Scenario>
{
    public void Configure(EntityTypeBuilder<Scenario> builder)
    {
        builder.ToTable("scenarios");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Nama).HasMaxLength(80).IsRequired();
        builder.Property(s => s.Input).HasColumnType("jsonb").IsRequired();
        builder.Property(s => s.HasilRingkas).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(s => s.UserId);
        builder.BelongsToUser();
    }
}

internal sealed class LegacyMonthConfiguration : IEntityTypeConfiguration<LegacyMonth>
{
    public void Configure(EntityTypeBuilder<LegacyMonth> builder)
    {
        builder.ToTable("legacy_months", t =>
            t.HasCheckConstraint("ck_legacy_months_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan")));
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Status).HasMaxLength(32).IsRequired();
        builder.Property(m => m.PendapatanRumus).HasMaxLength(200);
        builder.HasIndex(m => new { m.UserId, m.Bulan }).IsUnique();
        builder.BelongsToUser();
        builder.HasMany(m => m.Items).WithOne().HasForeignKey(i => i.LegacyMonthId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LegacyItemConfiguration : IEntityTypeConfiguration<LegacyItem>
{
    public void Configure(EntityTypeBuilder<LegacyItem> builder)
    {
        builder.ToTable("legacy_items");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.HasIndex(i => new { i.LegacyMonthId, i.PlatformId }).IsUnique();
        builder.HasIndex(i => i.PlatformId);
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(i => i.PlatformId).OnDelete(DeleteBehavior.Restrict);
    }
}

// Stored as [{"bulan":"2027-01","nominal":2250000}]; YearMonth is written as text so the column stays readable in psql.
internal static class JadwalJson
{
    private sealed record Row(string Bulan, long Nominal);

    public static string? Serialize(List<LoanRepayment>? value) =>
        value is null ? null : JsonSerializer.Serialize(value.Select(r => new Row(r.Bulan.ToString(), r.Nominal)));

    public static List<LoanRepayment>? Deserialize(string? json) =>
        json is null
            ? null
            : JsonSerializer.Deserialize<List<Row>>(json)!.Select(r => new LoanRepayment(YearMonth.Parse(r.Bulan), r.Nominal)).ToList();

    public static bool AreEqual(List<LoanRepayment>? a, List<LoanRepayment>? b) =>
        a is null || b is null ? a is null && b is null : a.SequenceEqual(b);

    public static int Hash(List<LoanRepayment>? value) =>
        value is null ? 0 : value.Aggregate(0, (hash, r) => HashCode.Combine(hash, r));

    public static List<LoanRepayment>? Clone(List<LoanRepayment>? value) => value?.ToList();
}
