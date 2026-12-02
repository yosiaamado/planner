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
            t.HasCheckConstraint("ck_settings_bulan_mulai_first_day", ConfigurationExtensions.FirstDayCheck("bulan_mulai_rencana"));
        });
        builder.HasKey(s => s.UserId);
        builder.Property(s => s.UserId).ValueGeneratedNever();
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
            "ck_platforms_jenis", "jenis in ('pemasukan','pemasukan_tambahan','pengeluaran_rutin','cicilan_utang')"));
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
