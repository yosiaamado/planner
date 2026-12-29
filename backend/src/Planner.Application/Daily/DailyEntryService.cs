using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Loans;
using Planner.Application.Platforms;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed class DailyEntryService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, DailyLinkResolver links, ILoanAutoStatus autoStatus, MonthBoundsGuard bounds, BudgetCycle cycle)
    : IApplicationService
{
    public async Task<DailyEntriesDto> ListAsync(YearMonth? bulan, string? kind, Guid? categoryId, CancellationToken ct)
    {
        var month = bulan ?? throw QueryParsing.Invalid("bulan", "Bulan wajib diisi.");
        var parsedKind = QueryParsing.ParseEnum<DailyKind>(kind, "kind");
        (await bounds.BeginAsync(ct)).NotAfterWindow("bulan", month).ThrowIfInvalid();

        var query = from t in db.Transactions.AsNoTracking()
                    join c in db.DailyCategories.AsNoTracking() on t.DailyCategoryId equals (Guid?)c.Id
                    where t.BulanAnggaran == month
                    select new { t, c };
        if (parsedKind is { } k)
        {
            query = query.Where(x => x.c.Kind == k);
        }

        if (categoryId is { } id)
        {
            query = query.Where(x => x.c.Id == id);
        }

        var rows = await query
            .OrderByDescending(x => x.t.Tanggal).ThenByDescending(x => x.t.CreatedAt).ThenByDescending(x => x.t.Id)
            .Take(DailyRules.MaxEntriesPerList + 1)
            .ToListAsync(ct);
        var truncated = rows.Count > DailyRules.MaxEntriesPerList;
        var days = rows.Take(DailyRules.MaxEntriesPerList)
            .GroupBy(x => x.t.Tanggal)
            .Select(g => new DailyDayDto(
                g.Key,
                g.Where(x => x.c.Kind == DailyKind.Expense).Sum(x => x.t.Nominal),
                g.Where(x => x.c.Kind == DailyKind.Income).Sum(x => x.t.Nominal),
                g.Select(x => ToDto(x.t, x.c)).ToList()))
            .ToList();
        return new DailyEntriesDto(month, days, truncated);
    }

    public async Task<DailyEntryDto> CreateAsync(DailyEntryRequest request, CancellationToken ct)
    {
        var tanggal = request.Tanggal!.Value;
        var bulan = await cycle.MonthOfAsync(tanggal, ct);
        (await bounds.BeginAsync(ct)).Month("tanggal", bulan).ThrowIfInvalid();
        var category = await RequireCategoryAsync(request.CategoryId!.Value, ct);
        EnsureNotArchived(category);

        var platform = await links.ResolveForWriteAsync(category.Kind, ct);
        platform.EnsureActive();
        var now = clock.Now;
        var transaction = new Transaction
        {
            UserId = currentUser.UserId,
            Tanggal = tanggal,
            BulanAnggaran = bulan,
            PlatformId = platform.Id,
            Nominal = request.Nominal!.Value,
            Keterangan = Clean(request.Catatan),
            DailyCategoryId = category.Id,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
        await dbTx.CommitAsync(ct);
        return ToDto(transaction, category);
    }

    public async Task<DailyEntryDto> UpdateAsync(Guid id, DailyEntryRequest request, CancellationToken ct)
    {
        var transaction = await RequireEntryAsync(id, ct);
        var tanggal = request.Tanggal!.Value;
        // Same date, same budget month: editing a note must not move an entry recorded under an earlier payday setting.
        var bulan = tanggal == transaction.Tanggal ? transaction.BulanAnggaran : await cycle.MonthOfAsync(tanggal, ct);
        (await bounds.BeginAsync(ct)).Month("tanggal", bulan).ThrowIfInvalid();
        var category = await RequireCategoryAsync(request.CategoryId!.Value, ct);
        if (category.Id != transaction.DailyCategoryId)
        {
            EnsureNotArchived(category);
        }

        var platform = await links.ResolveForWriteAsync(category.Kind, ct);
        if (platform.Id != transaction.PlatformId)
        {
            platform.EnsureActive();
        }

        var previousPlatformId = transaction.PlatformId;
        transaction.Tanggal = tanggal;
        transaction.BulanAnggaran = bulan;
        transaction.PlatformId = platform.Id;
        transaction.Nominal = request.Nominal!.Value;
        transaction.Keterangan = Clean(request.Catatan);
        transaction.DailyCategoryId = category.Id;
        transaction.UpdatedAt = clock.Now;

        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
        if (previousPlatformId != platform.Id)
        {
            await autoStatus.ReevaluateForPlatformAsync(previousPlatformId, ct);
        }

        await dbTx.CommitAsync(ct);
        return ToDto(transaction, category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var transaction = await RequireEntryAsync(id, ct);
        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        db.Transactions.Remove(transaction);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(transaction.PlatformId, ct);
        await dbTx.CommitAsync(ct);
    }

    private async Task<Transaction> RequireEntryAsync(Guid id, CancellationToken ct) =>
        await db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.DailyCategoryId != null, ct)
        ?? throw new NotFoundException("Catatan tidak ditemukan.");

    private async Task<DailyCategory> RequireCategoryAsync(Guid id, CancellationToken ct) =>
        await db.DailyCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Kategori tidak ditemukan.");

    private static void EnsureNotArchived(DailyCategory category)
    {
        if (category.IsArchived)
        {
            throw new DomainException(ErrorCodes.DailyCategoryArchived, $"Kategori {category.Name} sudah diarsipkan.");
        }
    }

    private static string? Clean(string? catatan) => string.IsNullOrWhiteSpace(catatan) ? null : catatan.Trim();

    private static DailyEntryDto ToDto(Transaction t, DailyCategory c) => new(
        t.Id, c.Kind, t.Tanggal, t.BulanAnggaran, t.Nominal, t.Keterangan, c.Id, c.Name, c.Icon, c.Warna, t.PlatformId,
        JakartaTime.ToLocal(t.CreatedAt), JakartaTime.ToLocal(t.UpdatedAt));
}
