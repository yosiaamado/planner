using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed class DailyBudgetService(IAppDbContext db, ICurrentUser currentUser, MonthBoundsGuard bounds) : IApplicationService
{
    public async Task<DailyBudgetsDto> GetAsync(YearMonth? bulan, CancellationToken ct)
    {
        var month = bulan ?? throw QueryParsing.Invalid("bulan", "Bulan wajib diisi.");
        (await bounds.BeginAsync(ct)).NotAfterWindow("bulan", month).ThrowIfInvalid();
        return await LoadAsync(month, ct);
    }

    public async Task<DailyBudgetsDto> PutAsync(PutDailyBudgetsRequest request, CancellationToken ct)
    {
        var month = request.Bulan!.Value;
        (await bounds.BeginAsync(ct)).Month("bulan", month).ThrowIfInvalid();

        var items = request.Items!;
        var ids = items.Select(i => i.CategoryId!.Value).ToList();
        var categories = await db.DailyCategories.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        if (categories.Count != ids.Count)
        {
            throw new NotFoundException("Kategori tidak ditemukan.");
        }

        if (categories.Values.Any(c => c.Kind != DailyKind.Expense))
        {
            throw QueryParsing.Invalid("items", "Budget hanya untuk kategori pengeluaran.");
        }

        var existing = await db.DailyCategoryBudgets.Where(b => b.Bulan == month && ids.Contains(b.CategoryId)).ToDictionaryAsync(b => b.CategoryId, ct);
        foreach (var item in items)
        {
            var categoryId = item.CategoryId!.Value;
            var nominal = item.Nominal!.Value;
            existing.TryGetValue(categoryId, out var row);
            if (nominal == 0)
            {
                if (row is not null)
                {
                    db.DailyCategoryBudgets.Remove(row);
                }
            }
            else if (row is null)
            {
                db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = currentUser.UserId, CategoryId = categoryId, Bulan = month, Nominal = nominal });
            }
            else
            {
                row.Nominal = nominal;
            }
        }

        await db.SaveChangesAsync(ct);
        return await LoadAsync(month, ct);
    }

    public async Task<CopyBudgetsResult> CopyAsync(CopyDailyBudgetsRequest request, CancellationToken ct)
    {
        var source = request.SourceMonth!.Value;
        var target = request.TargetMonth!.Value;
        (await bounds.BeginAsync(ct)).Month("sourceMonth", source).Month("targetMonth", target).ThrowIfInvalid();

        var rows = await db.DailyCategoryBudgets.AsNoTracking().Where(b => b.Bulan == source).ToListAsync(ct);
        var archived = (await db.DailyCategories.AsNoTracking().Where(c => c.IsArchived).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        var existing = await db.DailyCategoryBudgets.Where(b => b.Bulan == target).ToDictionaryAsync(b => b.CategoryId, ct);

        var copied = 0;
        var skipped = 0;
        foreach (var row in rows)
        {
            if (archived.Contains(row.CategoryId))
            {
                skipped++;
            }
            else if (existing.TryGetValue(row.CategoryId, out var current))
            {
                if (request.Overwrite)
                {
                    current.Nominal = row.Nominal;
                    copied++;
                }
                else
                {
                    skipped++;
                }
            }
            else
            {
                db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = currentUser.UserId, CategoryId = row.CategoryId, Bulan = target, Nominal = row.Nominal });
                copied++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new CopyBudgetsResult(copied, skipped);
    }

    private async Task<DailyBudgetsDto> LoadAsync(YearMonth month, CancellationToken ct)
    {
        var rows = await db.DailyCategoryBudgets.AsNoTracking()
            .Where(b => b.Bulan == month)
            .Join(db.DailyCategories.AsNoTracking(), b => b.CategoryId, c => c.Id, (b, c) => new { b.CategoryId, b.Nominal, c.SortOrder, c.Name })
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .ToListAsync(ct);
        return new DailyBudgetsDto(month, rows.Select(r => new DailyBudgetItemDto(r.CategoryId, r.Nominal)).ToList());
    }
}
