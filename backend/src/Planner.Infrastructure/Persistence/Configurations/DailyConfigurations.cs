using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Persistence.Configurations;

internal sealed class DailyCategoryConfiguration : IEntityTypeConfiguration<DailyCategory>
{
    public void Configure(EntityTypeBuilder<DailyCategory> builder)
    {
        builder.ToTable("daily_categories", t => t.HasCheckConstraint("ck_daily_categories_kind", "kind in ('expense','income')"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(40).IsRequired();
        builder.Property(c => c.NameNormalized).HasMaxLength(40).IsRequired();
        builder.Property(c => c.Icon).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Warna).HasColumnType("char(7)").IsRequired();
        builder.Property(c => c.IsArchived).HasDefaultValue(false);
        builder.HasIndex(c => new { c.UserId, c.Kind, c.NameNormalized }).IsUnique();
        builder.HasIndex(c => new { c.UserId, c.Kind, c.SortOrder });
        builder.BelongsToUser();
    }
}

internal sealed class DailyCategoryBudgetConfiguration : IEntityTypeConfiguration<DailyCategoryBudget>
{
    public void Configure(EntityTypeBuilder<DailyCategoryBudget> builder)
    {
        builder.ToTable("daily_category_budgets", t =>
        {
            t.HasCheckConstraint("ck_daily_category_budgets_nominal_positive", "nominal > 0");
            t.HasCheckConstraint("ck_daily_category_budgets_bulan_first_day", ConfigurationExtensions.FirstDayCheck("bulan"));
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.HasIndex(b => new { b.CategoryId, b.Bulan }).IsUnique();
        builder.HasIndex(b => new { b.UserId, b.Bulan });
        builder.BelongsToUser();
        builder.HasOne<DailyCategory>().WithMany().HasForeignKey(b => b.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
