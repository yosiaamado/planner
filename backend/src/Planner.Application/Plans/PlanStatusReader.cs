using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Daily;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Plans;

namespace Planner.Application.Plans;

public sealed class PlanStatusReader(IAppDbContext db, IAppClock clock, DailyLinkResolver dailyLinks) : IApplicationService
{
    // Status exists for months that have started, plus next month, which opens on payday (PlanCheckDate).
    public async Task<PlanStatusData> LoadAsync(YearMonth from, YearMonth to, CancellationToken ct)
    {
        var horizon = clock.CurrentMonth.AddMonths(1);
        var last = to < horizon ? to : horizon;
        if (last < from)
        {
            return PlanStatusData.Empty;
        }

        var months = Enumerable.Range(0, from.MonthsUntil(last) + 1).Select(from.AddMonths).ToList();
        var plans = await db.PlanItems.AsNoTracking()
            .Where(i => i.Bulan >= from && i.Bulan <= last)
            .GroupBy(i => new { i.PlatformId, i.Bulan })
            .Select(g => new { g.Key.PlatformId, g.Key.Bulan, Sum = g.Sum(i => i.Nominal) })
            .ToListAsync(ct);
        var realisasi = await db.Transactions.AsNoTracking()
            .Where(t => t.BulanAnggaran >= from && t.BulanAnggaran <= last)
            .GroupBy(t => new { t.PlatformId, t.BulanAnggaran })
            .Select(g => new { g.Key.PlatformId, g.Key.BulanAnggaran, Sum = g.Sum(t => t.Nominal) })
            .ToListAsync(ct);
        var lunas = (await db.BillAdjustments.AsNoTracking()
                .Where(a => a.Tipe == BillAdjustment.TandaiLunas && a.Bulan >= from && a.Bulan <= last)
                .Select(a => new { a.PlatformId, a.Bulan })
                .ToListAsync(ct))
            .Select(a => (a.PlatformId, a.Bulan))
            .ToHashSet();
        var checks = await db.PlanChecks.AsNoTracking().Where(c => c.Bulan >= from && c.Bulan <= last).ToListAsync(ct);

        var transactionIds = checks.Where(c => c.TransactionId is not null).Select(c => c.TransactionId!.Value).ToList();
        var transactionNominals = transactionIds.Count == 0
            ? []
            : await db.Transactions.AsNoTracking().Where(t => transactionIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.Nominal, ct);
        var entryIds = checks.Where(c => c.SavingsEntryId is not null).Select(c => c.SavingsEntryId!.Value).ToList();
        var entryNominals = entryIds.Count == 0
            ? []
            : await db.SavingsEntries.AsNoTracking().Where(e => entryIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Nominal, ct);

        var savingsPlans = await db.SavingsPlans.AsNoTracking()
            .Where(p => p.Bulan >= from && p.Bulan <= last)
            .ToDictionaryAsync(p => p.Bulan, p => p.Nominal, ct);
        var setor = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tipe == SavingsTipe.Setor && e.BulanAnggaran >= from && e.BulanAnggaran <= last)
            .GroupBy(e => e.BulanAnggaran)
            .Select(g => new { g.Key, Sum = g.Sum(e => e.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var (dailyExpense, dailyIncome) = await dailyLinks.GetPersistedAsync(ct);
        var batasGaji = await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
            ?? UserSettings.DefaultTanggalBatasGaji;

        return new PlanStatusData(
            clock.Today,
            batasGaji,
            months,
            plans.ToDictionary(p => (p.PlatformId, p.Bulan), p => p.Sum),
            realisasi.ToDictionary(r => (r.PlatformId, r.BulanAnggaran), r => r.Sum),
            lunas,
            checks.Where(c => c.PlatformId is not null).ToDictionary(c => (c.PlatformId!.Value, c.Bulan)),
            checks.Where(c => c.PlatformId is null).ToDictionary(c => c.Bulan),
            transactionNominals,
            entryNominals,
            savingsPlans,
            setor,
            dailyExpense,
            dailyIncome);
    }
}

public sealed class PlanStatusData(
    DateOnly today,
    int tanggalBatasGaji,
    IReadOnlyList<YearMonth> months,
    Dictionary<(Guid PlatformId, YearMonth Bulan), long> plans,
    Dictionary<(Guid PlatformId, YearMonth Bulan), long> realisasi,
    HashSet<(Guid PlatformId, YearMonth Bulan)> lunas,
    Dictionary<(Guid PlatformId, YearMonth Bulan), PlanCheck> checks,
    Dictionary<YearMonth, PlanCheck> savingsChecks,
    Dictionary<Guid, long> transactionNominals,
    Dictionary<Guid, long> entryNominals,
    Dictionary<YearMonth, long> savingsPlans,
    Dictionary<YearMonth, long> setor,
    Guid? dailyExpense,
    Guid? dailyIncome)
{
    public static PlanStatusData Empty { get; } = new(DateOnly.MinValue, UserSettings.DefaultTanggalBatasGaji, [], [], [], [], [], [], [], [], [], [], null, null);

    public IReadOnlyList<YearMonth> Months => months;

    public bool IsDailyLinked(Guid platformId) => platformId == dailyExpense || platformId == dailyIncome;

    public PlanCellStatusDto? Platform(Platform platform, YearMonth bulan)
    {
        if (!PlanCheckDate.IsCheckWindowOpen(bulan, today, platform.Jenis, platform.TanggalJatuhTempo, tanggalBatasGaji))
        {
            return null;
        }

        var rencana = plans.GetValueOrDefault((platform.Id, bulan));
        var real = realisasi.GetValueOrDefault((platform.Id, bulan));
        var check = checks.GetValueOrDefault((platform.Id, bulan));
        var ditandaiLunas = lunas.Contains((platform.Id, bulan));
        var checkRef = check is null
            ? null
            : new PlanCheckRef(check.TransactionId, check.TransactionId is { } id ? transactionNominals.GetValueOrDefault(id) : null);
        var checkable = !IsDailyLinked(platform.Id) && platform.IsActive && !ditandaiLunas && (check is not null || rencana > 0);
        return Build(rencana, real, check is not null, ditandaiLunas, checkable, checkRef);
    }

    public PlanCellStatusDto? Tabungan(YearMonth bulan)
    {
        if (!PlanCheckDate.IsCheckWindowOpen(bulan, today, Jenis.PengeluaranRutin, null, tanggalBatasGaji))
        {
            return null;
        }

        var rencana = savingsPlans.GetValueOrDefault(bulan);
        var check = savingsChecks.GetValueOrDefault(bulan);
        var checkRef = check is null
            ? null
            : new PlanCheckRef(check.SavingsEntryId, check.SavingsEntryId is { } id ? entryNominals.GetValueOrDefault(id) : null);
        return Build(rencana, setor.GetValueOrDefault(bulan), check is not null, false, check is not null || rencana > 0, checkRef);
    }

    private static PlanCellStatusDto? Build(long rencana, long realisasi, bool isChecked, bool ditandaiLunas, bool checkable, PlanCheckRef? check)
    {
        var evaluation = RencanaStatusCalculator.Evaluate(rencana, realisasi, isChecked || ditandaiLunas);
        if (evaluation is null && !isChecked && !ditandaiLunas)
        {
            return null;
        }

        evaluation ??= new RencanaEvaluation(RencanaStatus.TanpaRencana, 0, 0);
        return new PlanCellStatusDto(
            rencana,
            realisasi,
            evaluation.Sisa,
            evaluation.Lebih,
            evaluation.Status,
            isChecked,
            ditandaiLunas,
            checkable,
            check is null ? null : new PlanCheckRefDto(check.AutoId, check.AutoNominal));
    }

    private sealed record PlanCheckRef(Guid? AutoId, long? AutoNominal);
}
