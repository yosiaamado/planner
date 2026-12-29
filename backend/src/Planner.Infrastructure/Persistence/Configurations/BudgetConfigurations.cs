using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence.Configurations;

internal sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettings>
{
    public void Configure(EntityTypeBuilder<UserSettings> builder)
    {
        builder.ToTable("settings", t =>
        {
            t.HasCheckConstraint("ck_settings_tanggal_batas_gaji", "tanggal_batas_gaji between 1 and 28");
            t.HasCheckConstraint("ck_settings_saldo_awal_tabungan", "saldo_awal_tabungan >= 0");
            t.HasCheckConstraint("ck_settings_bulan_mulai_first_day", ConfigurationExtensions.FirstDayCheck("bulan_mulai_rencana"));
        });
        builder.HasKey(s => s.UserId);
        builder.Property(s => s.UserId).ValueGeneratedNever();
        builder.Property(s => s.SaldoAwalTabungan).HasDefaultValue(0L);
        builder.Property(s => s.TanggalBatasGaji).HasColumnType("smallint");
        builder.Property(s => s.Timezone).HasMaxLength(64).IsRequired();
        builder.Property(s => s.MataUang).HasMaxLength(8).IsRequired();
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(s => s.DailyExpensePlatformId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Platform>().WithMany().HasForeignKey(s => s.DailyIncomePlatformId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PlatformConfiguration : IEntityTypeConfiguration<Platform>
{
    public void Configure(EntityTypeBuilder<Platform> builder)
    {
        builder.ToTable("platforms", t => t.HasCheckConstraint(
            "ck_platforms_jenis", "jenis in ('pemasukan','pemasukan_tambahan','biaya_tetap','pengeluaran_rutin','cicilan_utang')"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(60).IsRequired();
        builder.Property(p => p.NameNormalized).HasMaxLength(60).IsRequired();
        builder.Property(p => p.Aliases).HasColumnType("text[]").HasDefaultValueSql("'{}'");
        builder.Property(p => p.Warna).HasMaxLength(7);
        builder.Property(p => p.Catatan).HasMaxLength(500);
        builder.Property(p => p.TanggalJatuhTempo).HasColumnType("smallint");
        builder.HasIndex(p => new { p.UserId, p.NameNormalized }).IsUnique();
        builder.BelongsToUser();
    }
}

internal sealed class PlanItemConfiguration : IEntityTypeConfiguration<PlanItem>
{
    public void Configure(EntityTypeBuilder<PlanItem> builder)
    {
        builder.ToTable("plan_items", t =>
        {
            t.HasCheckConstraint("ck_plan_items_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_plan_items_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan"));
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Catatan).HasMaxLength(200);
        builder.HasIndex(p => new { p.PlatformId, p.Bulan }).IsUnique().HasFilter("loan_id is null");
        builder.HasIndex(p => new { p.PlatformId, p.Bulan, p.LoanId }).IsUnique().HasFilter("loan_id is not null");
        builder.HasIndex(p => new { p.UserId, p.Bulan });
        builder.HasIndex(p => p.LoanId);
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(p => p.PlatformId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Loan>().WithMany().HasForeignKey(p => p.LoanId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("transactions", t =>
        {
            t.HasCheckConstraint("ck_transactions_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_transactions_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan_anggaran"));
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Keterangan).HasMaxLength(200);
        builder.HasIndex(t => new { t.UserId, t.BulanAnggaran });
        builder.HasIndex(t => new { t.UserId, t.Tanggal }).IsDescending(false, true);
        builder.HasIndex(t => t.PlatformId);
        builder.HasIndex(t => new { t.UserId, t.DailyCategoryId, t.BulanAnggaran }).HasFilter("daily_category_id is not null");
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(t => t.PlatformId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DailyCategory>().WithMany().HasForeignKey(t => t.DailyCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BillAdjustmentConfiguration : IEntityTypeConfiguration<BillAdjustment>
{
    public void Configure(EntityTypeBuilder<BillAdjustment> builder)
    {
        builder.ToTable("bill_adjustments", t =>
        {
            t.HasCheckConstraint("ck_bill_adjustments_tipe", "tipe in ('tandai_lunas')");
            t.HasCheckConstraint("ck_bill_adjustments_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan"));
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Tipe).HasMaxLength(32).IsRequired();
        builder.Property(b => b.Catatan).HasMaxLength(200);
        builder.HasIndex(b => new { b.UserId, b.PlatformId, b.Bulan, b.Tipe }).IsUnique();
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(b => b.PlatformId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BalanceAdjustmentConfiguration : IEntityTypeConfiguration<BalanceAdjustment>
{
    public void Configure(EntityTypeBuilder<BalanceAdjustment> builder)
    {
        builder.ToTable("balance_adjustments", t =>
        {
            t.HasCheckConstraint("ck_balance_adjustments_selisih", "selisih = saldo_nyata - saldo_tercatat");
            t.HasCheckConstraint("ck_balance_adjustments_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan_anggaran"));
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Catatan).HasMaxLength(200);
        builder.HasIndex(b => new { b.UserId, b.Tanggal });
        builder.BelongsToUser();
    }
}

internal sealed class SavingsEntryConfiguration : IEntityTypeConfiguration<SavingsEntry>
{
    public void Configure(EntityTypeBuilder<SavingsEntry> builder)
    {
        builder.ToTable("savings_entries", t =>
        {
            t.HasCheckConstraint("ck_savings_entries_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_savings_entries_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan_anggaran"));
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Keterangan).HasMaxLength(200);
        builder.HasIndex(e => new { e.UserId, e.Tanggal });
        builder.BelongsToUser();
    }
}

internal sealed class SavingsPlanConfiguration : IEntityTypeConfiguration<SavingsPlan>
{
    public void Configure(EntityTypeBuilder<SavingsPlan> builder)
    {
        builder.ToTable("savings_plans", t =>
        {
            t.HasCheckConstraint("ck_savings_plans_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_savings_plans_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan"));
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.HasIndex(e => new { e.UserId, e.Bulan }).IsUnique();
        builder.BelongsToUser();
    }
}

internal sealed class PlanCheckConfiguration : IEntityTypeConfiguration<PlanCheck>
{
    public void Configure(EntityTypeBuilder<PlanCheck> builder)
    {
        builder.ToTable("plan_checks", t =>
        {
            t.HasCheckConstraint(
                "ck_plan_checks_target",
                "(platform_id is not null and savings_entry_id is null) or (platform_id is null and transaction_id is null)");
            t.HasCheckConstraint("ck_plan_checks_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan"));
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => new { c.UserId, c.PlatformId, c.Bulan }).IsUnique().AreNullsDistinct(false);
        builder.HasIndex(c => c.TransactionId);
        builder.HasIndex(c => c.SavingsEntryId);
        builder.BelongsToUser();
        builder.HasOne<Platform>().WithMany().HasForeignKey(c => c.PlatformId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(c => c.TransactionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SavingsEntry>().WithMany().HasForeignKey(c => c.SavingsEntryId).OnDelete(DeleteBehavior.Cascade);
    }
}
