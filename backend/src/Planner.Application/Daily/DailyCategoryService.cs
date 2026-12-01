using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed class DailyCategoryService(IAppDbContext db, IAppClock clock, ICurrentUser currentUser, DailyCategoryDefaults defaults)
    : IApplicationService
{
    public async Task<IReadOnlyList<DailyCategoryDto>> ListAsync(string? kind, bool includeArchived, CancellationToken ct)
    {
        var parsed = QueryParsing.ParseEnum<DailyKind>(kind, "kind");
        await defaults.EnsureAsync(ct);

        var query = db.DailyCategories.AsNoTracking();
        if (parsed is { } k)
        {
            query = query.Where(c => c.Kind == k);
        }

        if (!includeArchived)
        {
            query = query.Where(c => !c.IsArchived);
        }

        var rows = await query.OrderBy(c => c.Kind).ThenBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var counts = await db.Transactions.AsNoTracking()
            .Where(t => t.DailyCategoryId != null)
            .GroupBy(t => t.DailyCategoryId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return rows.Select(c => ToDto(c, counts.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<DailyCategoryDto> CreateAsync(CreateDailyCategoryRequest request, CancellationToken ct)
    {
        var kind = QueryParsing.ParseEnum<DailyKind>(request.Kind, "kind")!.Value;
        var name = request.Name!.Trim();
        await defaults.EnsureAsync(ct);

        var existing = await db.DailyCategories.AsNoTracking().Where(c => c.Kind == kind)
            .Select(c => new { c.NameNormalized, c.SortOrder })
            .ToListAsync(ct);
        if (existing.Count >= DailyRules.MaxCategoriesPerKind)
        {
            throw new DomainException(ErrorCodes.DailyCategoryLimit, $"Maksimal {DailyRules.MaxCategoriesPerKind} kategori per jenis.");
        }

        var normalized = QueryParsing.NormalizeName(name);
        if (existing.Any(c => c.NameNormalized == normalized))
        {
            throw NameTaken();
        }

        var now = clock.Now;
        var category = new DailyCategory
        {
            UserId = currentUser.UserId,
            Kind = kind,
            Name = name,
            NameNormalized = normalized,
            Icon = request.Icon!,
            Warna = request.Warna!.ToUpperInvariant(),
            SortOrder = existing.Count == 0 ? 1 : existing.Max(c => c.SortOrder) + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.DailyCategories.Add(category);
        await SaveUniqueAsync(ct);
        return ToDto(category, 0);
    }

    public async Task<DailyCategoryDto> UpdateAsync(Guid id, UpdateDailyCategoryRequest request, CancellationToken ct)
    {
        var category = await db.DailyCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Kategori tidak ditemukan.");
        var name = request.Name!.Trim();
        var normalized = QueryParsing.NormalizeName(name);
        if (await db.DailyCategories.AnyAsync(c => c.Id != id && c.Kind == category.Kind && c.NameNormalized == normalized, ct))
        {
            throw NameTaken();
        }

        category.Name = name;
        category.NameNormalized = normalized;
        category.Icon = request.Icon!;
        category.Warna = request.Warna!.ToUpperInvariant();
        category.UpdatedAt = clock.Now;
        await SaveUniqueAsync(ct);
        return await ToDtoAsync(category, ct);
    }

    public Task<DailyCategoryDto> ArchiveAsync(Guid id, CancellationToken ct) => SetArchivedAsync(id, true, ct);

    public Task<DailyCategoryDto> UnarchiveAsync(Guid id, CancellationToken ct) => SetArchivedAsync(id, false, ct);

    public async Task ReorderAsync(ReorderDailyCategoriesRequest request, CancellationToken ct)
    {
        var kind = QueryParsing.ParseEnum<DailyKind>(request.Kind, "kind")!.Value;
        var ids = request.Ids!;
        var categories = await db.DailyCategories.Where(c => c.Kind == kind && ids.Contains(c.Id)).ToListAsync(ct);
        if (categories.Count != ids.Count)
        {
            throw QueryParsing.Invalid("ids", "Daftar id berisi kategori yang tidak dikenal.");
        }

        var now = clock.Now;
        var byId = categories.ToDictionary(c => c.Id);
        for (var i = 0; i < ids.Count; i++)
        {
            var category = byId[ids[i]];
            if (category.SortOrder != i + 1)
            {
                category.SortOrder = i + 1;
                category.UpdatedAt = now;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<DailyCategoryDto> SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var category = await db.DailyCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Kategori tidak ditemukan.");
        if (category.IsArchived != archived)
        {
            category.IsArchived = archived;
            category.UpdatedAt = clock.Now;
            await db.SaveChangesAsync(ct);
        }

        return await ToDtoAsync(category, ct);
    }

    private const string UniqueViolationSqlState = "23505";

    private async Task SaveUniqueAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is DbException { SqlState: UniqueViolationSqlState })
        {
            throw NameTaken();
        }
    }

    private async Task<DailyCategoryDto> ToDtoAsync(DailyCategory category, CancellationToken ct) =>
        ToDto(category, await db.Transactions.CountAsync(t => t.DailyCategoryId == category.Id, ct));

    private static DomainException NameTaken() =>
        new(ErrorCodes.DailyCategoryNameTaken, "Nama kategori sudah dipakai untuk jenis ini.");

    private static DailyCategoryDto ToDto(DailyCategory c, int entryCount) =>
        new(c.Id, c.Kind, c.Name, c.Icon, c.Warna, c.SortOrder, c.IsArchived, entryCount);
}
