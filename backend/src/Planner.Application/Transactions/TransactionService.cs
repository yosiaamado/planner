using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Bills;
using Planner.Application.Common;
using Planner.Application.Loans;
using Planner.Application.Platforms;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Transactions;

public sealed class TransactionService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, BillService bills, ILoanAutoStatus autoStatus, MonthBoundsGuard bounds)
    : IApplicationService
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;
    private const int MaxPage = 1_000_000;

    public async Task<Page<TransactionDto>> ListAsync(TransactionFilter filter, CancellationToken ct)
    {
        var page = filter.Page ?? 1;
        var pageSize = filter.PageSize ?? DefaultPageSize;
        if (page is < 1 or > MaxPage)
        {
            throw QueryParsing.Invalid("page", "Halaman harus antara 1 dan 1.000.000.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            throw QueryParsing.Invalid("pageSize", "Ukuran halaman harus antara 1 dan 200.");
        }

        var jenis = QueryParsing.ParseEnum<Jenis>(filter.Jenis, "jenis");
        var query = from t in db.Transactions.AsNoTracking()
                    join p in db.Platforms.AsNoTracking() on t.PlatformId equals p.Id
                    join c in db.DailyCategories.AsNoTracking() on t.DailyCategoryId equals c.Id into categories
                    from c in categories.DefaultIfEmpty()
                    select new { t, p, c };
        if (filter.Bulan is { } bulan)
        {
            query = query.Where(x => x.t.BulanAnggaran == bulan);
        }

        if (filter.PlatformId is { } platformId)
        {
            query = query.Where(x => x.t.PlatformId == platformId);
        }

        if (jenis is { } j)
        {
            query = query.Where(x => x.p.Jenis == j);
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var pattern = "%" + filter.Q.Trim().ToLowerInvariant().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(x => x.t.Keterangan != null && EF.Functions.Like(x.t.Keterangan.ToLower(), pattern, "\\"));
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(x => x.t.Tanggal).ThenByDescending(x => x.t.CreatedAt).ThenBy(x => x.t.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue)).Take(pageSize)
            .ToListAsync(ct);
        return new Page<TransactionDto>(rows.Select(x => ToDto(x.t, x.p, x.c)).ToList(), page, pageSize, total);
    }

    public async Task<TransactionResult> CreateAsync(CreateTransactionRequest request, CancellationToken ct)
    {
        var platform = await db.RequireAsync(request.PlatformId!.Value, ct);
        platform.EnsureActive();
        var tanggal = request.Tanggal!.Value;
        var bulanAnggaran = request.BulanAnggaran ?? BudgetMonthRule.Default(tanggal, platform.Jenis, await BatasGajiAsync(ct));
        (await bounds.BeginAsync(ct)).Month(request.BulanAnggaran is null ? "tanggal" : "bulanAnggaran", bulanAnggaran).ThrowIfInvalid();
        var now = clock.Now;
        var transaction = new Transaction
        {
            UserId = currentUser.UserId,
            Tanggal = tanggal,
            BulanAnggaran = bulanAnggaran,
            PlatformId = platform.Id,
            Nominal = request.Nominal!.Value,
            Keterangan = Clean(request.Keterangan),
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
        await dbTx.CommitAsync(ct);
        return await ResultAsync(transaction, platform, ct);
    }

    public async Task<TransactionResult> UpdateAsync(Guid id, UpdateTransactionRequest request, CancellationToken ct)
    {
        var transaction = await db.Transactions.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException();
        if (transaction.DailyCategoryId is not null)
        {
            throw new DomainException(ErrorCodes.DailyEntryManaged, "Catatan Daily Budget diubah lewat /api/daily/entries.");
        }

        (await bounds.BeginAsync(ct)).Month("bulanAnggaran", request.BulanAnggaran).ThrowIfInvalid();
        var platform = await db.RequireAsync(request.PlatformId!.Value, ct);
        var previousPlatformId = transaction.PlatformId;
        if (platform.Id != previousPlatformId)
        {
            platform.EnsureActive();
        }

        var movedAway = platform.Id != previousPlatformId || request.BulanAnggaran!.Value != transaction.BulanAnggaran;
        if (movedAway)
        {
            // A plan check says "this transaction settled the cell"; once it leaves the cell the check would be stale.
            db.PlanChecks.RemoveRange(await db.PlanChecks.Where(c => c.TransactionId == id).ToListAsync(ct));
        }

        transaction.Tanggal = request.Tanggal!.Value;
        transaction.BulanAnggaran = request.BulanAnggaran!.Value;
        transaction.PlatformId = platform.Id;
        transaction.Nominal = request.Nominal!.Value;
        transaction.Keterangan = Clean(request.Keterangan);
        transaction.UpdatedAt = clock.Now;

        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
        if (previousPlatformId != platform.Id)
        {
            await autoStatus.ReevaluateForPlatformAsync(previousPlatformId, ct);
        }

        await dbTx.CommitAsync(ct);
        return await ResultAsync(transaction, platform, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var transaction = await db.Transactions.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException();
        await using var dbTx = await db.Database.BeginTransactionAsync(ct);
        db.Transactions.Remove(transaction);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(transaction.PlatformId, ct);
        await dbTx.CommitAsync(ct);
    }

    private async Task<TransactionResult> ResultAsync(Transaction transaction, Platform platform, CancellationToken ct)
    {
        var bill = platform.Jenis.IsBill() ? await bills.GetItemAsync(platform.Id, transaction.BulanAnggaran, ct) : null;
        return new TransactionResult(ToDto(transaction, platform), bill);
    }

    private async Task<int> BatasGajiAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
        ?? UserSettings.DefaultTanggalBatasGaji;

    private static string? Clean(string? keterangan) => string.IsNullOrWhiteSpace(keterangan) ? null : keterangan.Trim();

    private static TransactionDto ToDto(Transaction t, Platform p, DailyCategory? category = null) => new(
        t.Id, t.Tanggal, t.BulanAnggaran, t.PlatformId, p.Name, p.Jenis, t.Nominal, t.Keterangan,
        JakartaTime.ToLocal(t.CreatedAt), JakartaTime.ToLocal(t.UpdatedAt),
        category?.Id, category?.Name, category?.Kind);
}
