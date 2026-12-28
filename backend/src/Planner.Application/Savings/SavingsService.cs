using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Export;
using Planner.Application.Plans;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Plans;

namespace Planner.Application.Savings;

public sealed class SavingsService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, MonthBoundsGuard bounds, PlanStatusReader statusReader)
    : IApplicationService
{
    private const string UniqueViolationSqlState = "23505";

    public async Task<SavingsLedgerDto> GetAsync(CancellationToken ct)
    {
        var saldoAwal = await SaldoAwalAsync(ct);
        var ordered = SavingsLedger.Order(await db.SavingsEntries.AsNoTracking().ToListAsync(ct));
        var linked = (await db.PlanChecks.AsNoTracking()
                .Where(c => c.SavingsEntryId != null).Select(c => c.SavingsEntryId!.Value).ToListAsync(ct))
            .ToHashSet();
        var balances = SavingsLedger.Balances(saldoAwal, ordered);
        var entries = ordered
            .Select((e, i) => ToDto(e, balances[i + 1], linked.Contains(e.Id)))
            .Reverse()
            .ToList();
        return new SavingsLedgerDto(saldoAwal, balances[^1], entries);
    }

    public async Task<long> BalanceAsync(CancellationToken ct)
    {
        var saldoAwal = await SaldoAwalAsync(ct);
        var net = await db.SavingsEntries.AsNoTracking()
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        return saldoAwal + net;
    }

    public async Task<SavingsEntryDto> CreateEntryAsync(CreateSavingsEntryRequest request, CancellationToken ct)
    {
        var tanggal = request.Tanggal!.Value;
        if (tanggal > clock.Today)
        {
            throw QueryParsing.Invalid("tanggal", "Tanggal tidak boleh di masa depan.");
        }

        var bulan = request.BulanAnggaran ?? YearMonth.From(tanggal);
        (await bounds.BeginAsync(ct)).Month(request.BulanAnggaran is null ? "tanggal" : "bulanAnggaran", bulan).ThrowIfInvalid();

        var entry = new SavingsEntry
        {
            UserId = currentUser.UserId,
            Tanggal = tanggal,
            BulanAnggaran = bulan,
            Tipe = request.Tipe!.Value,
            Nominal = request.Nominal!.Value,
            Keterangan = string.IsNullOrWhiteSpace(request.Keterangan) ? null : request.Keterangan.Trim(),
            CreatedAt = clock.Now,
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockSavingsAsync(ct);
        var saldoAwal = await SaldoAwalAsync(ct);
        var existing = SavingsLedger.Order(await db.SavingsEntries.AsNoTracking().ToListAsync(ct));
        var position = existing.Count(e => e.Tanggal < entry.Tanggal || (e.Tanggal == entry.Tanggal && e.CreatedAt <= entry.CreatedAt));
        if (entry.Tipe == SavingsTipe.Tarik)
        {
            var balances = SavingsLedger.Balances(saldoAwal, existing);
            var maksTarik = balances.Skip(position).Min();
            if (entry.Nominal > maksTarik)
            {
                var tersedia = Math.Max(0, maksTarik);
                throw new DomainException(
                    ErrorCodes.SavingsInsufficient,
                    $"Saldo tabungan tidak cukup. Maksimal penarikan pada tanggal ini {MarkdownFormat.Rupiah(tersedia)}.",
                    new Dictionary<string, object?> { ["saldoTersedia"] = tersedia });
            }
        }

        db.SavingsEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        existing.Insert(position, entry);
        var after = SavingsLedger.Balances(saldoAwal, existing)[position + 1];
        return ToDto(entry, after, false);
    }

    public async Task DeleteEntryAsync(Guid id, CancellationToken ct)
    {
        var entry = await db.SavingsEntries.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockSavingsAsync(ct);
        await EnsureStaysNonNegativeAsync(entry, ct);
        db.SavingsEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<SavingsPlanDto> PutPlanAsync(PutSavingsPlanRequest request, CancellationToken ct)
    {
        var bulan = request.Bulan!.Value;
        var nominal = request.Nominal!.Value;
        (await bounds.BeginAsync(ct)).Month("bulan", bulan).ThrowIfInvalid();
        var plan = await db.SavingsPlans.FirstOrDefaultAsync(p => p.Bulan == bulan, ct);
        if (nominal == 0)
        {
            if (plan is not null)
            {
                db.SavingsPlans.Remove(plan);
            }
        }
        else if (plan is null)
        {
            db.SavingsPlans.Add(NewPlan(bulan, nominal));
        }
        else
        {
            plan.Nominal = nominal;
            plan.UpdatedAt = clock.Now;
        }

        await db.SaveChangesAsync(ct);
        return new SavingsPlanDto(bulan, nominal);
    }

    public async Task<FillPlanResponse> FillPlanAsync(FillSavingsPlanRequest request, CancellationToken ct)
    {
        var from = request.From!.Value;
        var to = request.To!.Value;
        var nominal = request.Nominal!.Value;
        var onlyEmpty = request.OnlyEmpty ?? false;
        (await bounds.BeginAsync(ct)).Month("from", from).Month("to", to).ThrowIfInvalid();

        var existing = await db.SavingsPlans.Where(p => p.Bulan >= from && p.Bulan <= to).ToDictionaryAsync(p => p.Bulan, ct);
        int updated = 0, skipped = 0;
        for (var month = from; month <= to; month = month.AddMonths(1))
        {
            var plan = existing.GetValueOrDefault(month);
            if (onlyEmpty && plan is not null)
            {
                skipped++;
            }
            else if (nominal == 0)
            {
                if (plan is not null)
                {
                    db.SavingsPlans.Remove(plan);
                    updated++;
                }
            }
            else if (plan is null)
            {
                db.SavingsPlans.Add(NewPlan(month, nominal));
                updated++;
            }
            else
            {
                plan.Nominal = nominal;
                plan.UpdatedAt = clock.Now;
                updated++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new FillPlanResponse(updated, skipped);
    }

    public async Task<PlanCellStatusDto> CheckPlanAsync(SavingsPlanCheckRequest request, CancellationToken ct)
    {
        var bulan = request.Bulan!.Value;
        (await bounds.BeginAsync(ct)).Month("bulan", bulan).ThrowIfInvalid();
        // Jenis is a non-Pemasukan stand-in: savings follow the same check window and date as expenses.
        var batasGaji = await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
            ?? UserSettings.DefaultTanggalBatasGaji;
        if (!PlanCheckDate.IsCheckWindowOpen(bulan, clock.Today, Jenis.PengeluaranRutin, null, batasGaji))
        {
            throw new DomainException(ErrorCodes.AdjustmentFutureMonth, "Bulan yang belum berjalan tidak bisa dicentang.");
        }

        var rencana = await db.SavingsPlans.AsNoTracking().Where(p => p.Bulan == bulan).Select(p => (long?)p.Nominal).FirstOrDefaultAsync(ct) ?? 0;
        if (rencana == 0)
        {
            throw new DomainException(ErrorCodes.NoPlan, "Tidak ada rencana di bulan ini.");
        }

        if (await db.PlanChecks.AnyAsync(c => c.PlatformId == null && c.Bulan == bulan, ct))
        {
            throw AlreadyChecked();
        }

        var setor = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tipe == SavingsTipe.Setor && e.BulanAnggaran == bulan)
            .SumAsync(e => (long?)e.Nominal, ct) ?? 0;
        var sisa = rencana - setor;
        var now = clock.Now;
        var check = new PlanCheck { UserId = currentUser.UserId, Bulan = bulan, CreatedAt = now };
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (sisa > 0)
            {
                var entry = new SavingsEntry
                {
                    UserId = currentUser.UserId,
                    Tanggal = PlanCheckDate.For(bulan, clock.Today, Jenis.PengeluaranRutin, null, batasGaji),
                    BulanAnggaran = bulan,
                    Tipe = SavingsTipe.Setor,
                    Nominal = sisa,
                    Keterangan = SavingsRules.SetoranRencana,
                    CreatedAt = now,
                };
                db.SavingsEntries.Add(entry);
                check.SavingsEntryId = entry.Id;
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

            await tx.CommitAsync(ct);
        }

        return (await statusReader.LoadAsync(bulan, bulan, ct)).Tabungan(bulan)!;
    }

    public async Task UncheckPlanAsync(YearMonth bulan, CancellationToken ct)
    {
        var check = await db.PlanChecks.FirstOrDefaultAsync(c => c.PlatformId == null && c.Bulan == bulan, ct)
            ?? throw new NotFoundException();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockSavingsAsync(ct);
        if (check.SavingsEntryId is { } entryId && await db.SavingsEntries.FirstOrDefaultAsync(e => e.Id == entryId, ct) is { } entry)
        {
            await EnsureStaysNonNegativeAsync(entry, ct);
            db.SavingsEntries.Remove(entry);
        }

        db.PlanChecks.Remove(check);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task EnsureStaysNonNegativeAsync(SavingsEntry removed, CancellationToken ct)
    {
        var remaining = SavingsLedger.Order(
            (await db.SavingsEntries.AsNoTracking().ToListAsync(ct)).Where(e => e.Id != removed.Id));
        if (SavingsLedger.FirstNegative(await SaldoAwalAsync(ct), remaining) is { } date)
        {
            throw new DomainException(
                ErrorCodes.SavingsBalanceNegative,
                $"Tidak bisa dihapus: saldo tabungan akan minus pada {SavingsLedger.ShortDate(date)}.",
                SavingsLedger.TanggalExtension(date));
        }
    }

    private async Task<long> SaldoAwalAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().Select(s => (long?)s.SaldoAwalTabungan).FirstOrDefaultAsync(ct) ?? 0;

    private SavingsPlan NewPlan(YearMonth bulan, long nominal) => new()
    {
        UserId = currentUser.UserId,
        Bulan = bulan,
        Nominal = nominal,
        CreatedAt = clock.Now,
        UpdatedAt = clock.Now,
    };

    private static DomainException AlreadyChecked() => new(ErrorCodes.PlanAlreadyChecked, "Rencana ini sudah dicentang.");

    private static SavingsEntryDto ToDto(SavingsEntry e, long saldoSetelah, bool dariRencana) => new(
        e.Id, e.Tanggal, e.BulanAnggaran, e.Tipe, e.Nominal, e.Keterangan, saldoSetelah, dariRencana, JakartaTime.ToLocal(e.CreatedAt));
}
