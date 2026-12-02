using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Application.Loans;
using Planner.Application.Platforms;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Plans;

namespace Planner.Application.Plans;

public sealed class PlanCheckService(
    IAppDbContext db,
    IAppClock clock,
    ICurrentUser currentUser,
    MonthBoundsGuard bounds,
    ILoanAutoStatus autoStatus,
    DailyLinkResolver dailyLinks,
    PlanStatusReader statusReader) : IApplicationService
{
    public const string Keterangan = "Realisasi rencana";
    private const string UniqueViolationSqlState = "23505";

    public async Task<PlanCellStatusDto> CheckAsync(CreatePlanCheckRequest request, CancellationToken ct)
    {
        var bulan = request.Bulan!.Value;
        (await bounds.BeginAsync(ct)).Month("bulan", bulan).ThrowIfInvalid();
        var platform = await db.Platforms.FirstOrDefaultAsync(p => p.Id == request.PlatformId!.Value, ct)
            ?? throw new NotFoundException();

        var (dailyExpense, dailyIncome) = await dailyLinks.GetPersistedAsync(ct);
        if (platform.Id == dailyExpense || platform.Id == dailyIncome)
        {
            throw new DomainException(
                ErrorCodes.PlatformDailyLinked,
                "Baris Daily Budget tidak bisa dicentang. Catat lewat Daily Budget.",
                new Dictionary<string, object?> { ["kind"] = platform.Id == dailyExpense ? "expense" : "income" });
        }

        platform.EnsureActive();
        var batasGaji = await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
            ?? UserSettings.DefaultTanggalBatasGaji;
        var tanggal = PlanCheckDate.For(bulan, clock.Today, platform.Jenis, platform.TanggalJatuhTempo, batasGaji);
        if (!PlanCheckDate.IsCheckWindowOpen(bulan, clock.Today, platform.Jenis, platform.TanggalJatuhTempo, batasGaji))
        {
            throw new DomainException(ErrorCodes.AdjustmentFutureMonth, "Bulan yang belum berjalan tidak bisa dicentang.");
        }

        var rencana = await db.PlanItems.AsNoTracking()
            .Where(i => i.PlatformId == platform.Id && i.Bulan == bulan)
            .SumAsync(i => (long?)i.Nominal, ct) ?? 0;
        if (rencana == 0)
        {
            throw new DomainException(ErrorCodes.NoPlan, "Tidak ada rencana di bulan ini.");
        }

        if (await db.BillAdjustments.AnyAsync(
                a => a.PlatformId == platform.Id && a.Bulan == bulan && a.Tipe == BillAdjustment.TandaiLunas, ct))
        {
            throw new DomainException(ErrorCodes.AdjustmentExists, "Tagihan ini sudah ditandai lunas.");
        }

        if (await db.PlanChecks.AnyAsync(c => c.PlatformId == platform.Id && c.Bulan == bulan, ct))
        {
            throw AlreadyChecked();
        }

        var realisasi = await db.Transactions.AsNoTracking()
            .Where(t => t.PlatformId == platform.Id && t.BulanAnggaran == bulan)
            .SumAsync(t => (long?)t.Nominal, ct) ?? 0;
        var sisa = rencana - realisasi;
        var now = clock.Now;
        var check = new PlanCheck { UserId = currentUser.UserId, PlatformId = platform.Id, Bulan = bulan, CreatedAt = now };

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (sisa > 0)
            {
                var transaction = new Transaction
                {
                    UserId = currentUser.UserId,
                    Tanggal = tanggal,
                    BulanAnggaran = bulan,
                    PlatformId = platform.Id,
                    Nominal = sisa,
                    Keterangan = Keterangan,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                db.Transactions.Add(transaction);
                check.TransactionId = transaction.Id;
            }

            db.PlanChecks.Add(check);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is DbException { SqlState: UniqueViolationSqlState })
            {
                throw AlreadyChecked();
            }

            await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
            await tx.CommitAsync(ct);
        }

        return (await statusReader.LoadAsync(bulan, bulan, ct)).Platform(platform, bulan)!;
    }

    public async Task UncheckAsync(string? platformId, string? bulan, CancellationToken ct)
    {
        var (platform, month) = ParseQuery(platformId, bulan);
        var check = await db.PlanChecks.FirstOrDefaultAsync(c => c.PlatformId == platform && c.Bulan == month, ct)
            ?? throw new NotFoundException();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var affected = new HashSet<Guid> { platform };
        if (check.TransactionId is { } transactionId
            && await db.Transactions.FirstOrDefaultAsync(t => t.Id == transactionId, ct) is { } transaction)
        {
            db.Transactions.Remove(transaction);
            affected.Add(transaction.PlatformId);
        }

        db.PlanChecks.Remove(check);
        await db.SaveChangesAsync(ct);
        foreach (var id in affected)
        {
            await autoStatus.ReevaluateForPlatformAsync(id, ct);
        }

        await tx.CommitAsync(ct);
    }

    private static (Guid PlatformId, YearMonth Bulan) ParseQuery(string? platformId, string? bulan)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Guid.TryParse(platformId, out var platform))
        {
            errors["platformId"] = ["Platform wajib diisi."];
        }

        if (!YearMonth.TryParse(bulan, out var month))
        {
            errors["bulan"] = [string.IsNullOrWhiteSpace(bulan) ? "Bulan wajib diisi." : "Format bulan harus yyyy-MM."];
        }

        if (errors.Count > 0)
        {
            throw new DomainException(
                ErrorCodes.ValidationFailed,
                "Periksa kembali isian Anda.",
                new Dictionary<string, object?> { ["errors"] = errors });
        }

        return (platform, month);
    }

    private static DomainException AlreadyChecked() => new(ErrorCodes.PlanAlreadyChecked, "Rencana ini sudah dicentang.");
}
