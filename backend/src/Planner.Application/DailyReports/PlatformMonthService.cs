using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Application.Platforms;
using Planner.Domain.Common;

namespace Planner.Application.DailyReports;

public sealed class PlatformMonthService(IAppDbContext db, DailyLinkResolver dailyLinks, MonthBoundsGuard bounds) : IApplicationService
{
    private const string UncategorizedName = "Tanpa kategori";
    private const string UncategorizedIcon = "circle-ellipsis";
    private const string UncategorizedColor = "#94A3B8";

    public async Task<PlatformMonthDto> GetAsync(Guid? platformId, YearMonth? bulan, CancellationToken ct)
    {
        if (platformId is null)
        {
            throw QueryParsing.Invalid("platformId", "Platform wajib diisi.");
        }

        if (bulan is null)
        {
            throw QueryParsing.Invalid("bulan", "Bulan wajib diisi.");
        }

        var month = bulan.Value;
        (await bounds.BeginAsync(ct)).NotAfterWindow("bulan", month).ThrowIfInvalid();
        var platform = await db.RequireAsync(platformId.Value, ct);
        var kind = DailyLinkMarker.For(platform.Id, await dailyLinks.GetPersistedAsync(ct))
            ?? throw new DomainException(ErrorCodes.PlatformNotDailyLinked, "Platform ini tidak tertaut ke Daily Budget.");

        var rencana = await db.PlanItems.AsNoTracking()
            .Where(i => i.PlatformId == platform.Id && i.Bulan == month)
            .SumAsync(i => (long?)i.Nominal, ct) ?? 0;

        var inMonth = db.Transactions.AsNoTracking().Where(t => t.PlatformId == platform.Id && t.BulanAnggaran == month);

        var perCategory = await inMonth
            .Where(t => t.DailyCategoryId != null)
            .GroupBy(t => t.DailyCategoryId!.Value)
            .Select(g => new { CategoryId = g.Key, Total = g.Sum(t => t.Nominal), Count = g.Count() })
            .ToListAsync(ct);
        var perDay = await inMonth
            .Where(t => t.DailyCategoryId != null)
            .GroupBy(t => t.Tanggal)
            .Select(g => new { Tanggal = g.Key, Total = g.Sum(t => t.Nominal) })
            .ToDictionaryAsync(x => x.Tanggal, x => x.Total, ct);
        var other = await inMonth
            .Where(t => t.DailyCategoryId == null)
            .GroupBy(_ => 1)
            .Select(g => new { Total = g.Sum(t => t.Nominal), Count = g.Count() })
            .FirstOrDefaultAsync(ct);

        var categoryIds = perCategory.Select(x => x.CategoryId).ToList();
        var categoryById = await db.DailyCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, ct);

        var entryRows = await (
            from t in inMonth
            where t.DailyCategoryId != null
            join c in db.DailyCategories.AsNoTracking() on t.DailyCategoryId equals c.Id
            orderby t.Tanggal descending, t.CreatedAt descending, t.Id
            select new { t, c })
            .Take(DailyRules.MaxEntriesPerList + 1)
            .ToListAsync(ct);
        var truncated = entryRows.Count > DailyRules.MaxEntriesPerList;

        var days = entryRows.Take(DailyRules.MaxEntriesPerList)
            .GroupBy(r => r.t.Tanggal)
            .Select(g => new PlatformMonthDayDto(g.Key, perDay[g.Key], g.Select(r => ToEntry(r.t, r.c)).ToList()))
            .ToList();

        var categories = perCategory
            .Select(x => (Category: categoryById[x.CategoryId], x.Total, x.Count))
            .OrderBy(x => x.Category.SortOrder).ThenBy(x => x.Category.Name, StringComparer.Ordinal)
            .Select(x => new PlatformMonthCategoryDto(
                x.Category.Id, x.Category.Name, x.Category.Icon, x.Category.Warna, x.Total, x.Count))
            .ToList();
        var dailyTotal = perCategory.Sum(x => x.Total);
        var otherTotal = other?.Total ?? 0;
        if (otherTotal > 0)
        {
            categories.Add(new PlatformMonthCategoryDto(null, UncategorizedName, UncategorizedIcon, UncategorizedColor, otherTotal, other!.Count));
        }

        return new PlatformMonthDto(
            platform.Id, platform.Name, kind, month, rencana, dailyTotal + otherTotal, dailyTotal, otherTotal, days, categories, truncated);
    }

    private static DailyEntryDto ToEntry(Domain.Entities.Transaction t, Domain.Entities.DailyCategory c) => new(
        t.Id, c.Kind, t.Tanggal, t.BulanAnggaran, t.Nominal, t.Keterangan, c.Id, c.Name, c.Icon, c.Warna,
        t.PlatformId, JakartaTime.ToLocal(t.CreatedAt), JakartaTime.ToLocal(t.UpdatedAt));
}
