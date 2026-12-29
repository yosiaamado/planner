using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Export;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Export;

public sealed class BackupExporter(IAppDbContext db, IAppClock clock, ICurrentUser currentUser, Planner.Application.JoinPlans.JoinPlanAccess joinPlans, Planner.Application.Common.BudgetCycle cycle)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public async Task<ExportFile> ExportAsync(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == currentUser.UserId, ct);
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new UserSettings { TanggalSaldoAwal = clock.Today, BulanMulaiRencana = await cycle.CurrentMonthAsync(ct) };
        var platforms = await db.Platforms.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync(ct);
        var nameById = platforms.ToDictionary(p => p.Id, p => p.Name);

        var manualPlans = await db.PlanItems.AsNoTracking().Where(p => p.LoanId == null).ToListAsync(ct);
        var loans = await db.Loans.AsNoTracking().OrderBy(l => l.CreatedAt).ThenBy(l => l.Id).ToListAsync(ct);
        var transactions = await db.Transactions.AsNoTracking().OrderBy(t => t.Tanggal).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync(ct);
        var adjustments = await db.BillAdjustments.AsNoTracking().OrderBy(a => a.Bulan).ThenBy(a => a.CreatedAt).ToListAsync(ct);
        var balanceAdjustments = await db.BalanceAdjustments.AsNoTracking()
            .OrderBy(a => a.Tanggal).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id).ToListAsync(ct);
        var savingsEntries = await db.SavingsEntries.AsNoTracking()
            .OrderBy(e => e.Tanggal).ThenBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ct);
        var joinPlanEntries = await db.JoinPlanEntries.AsNoTracking()
            .OrderBy(e => e.Tanggal).ThenBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ct);
        var joinPlanNames = await joinPlans.PlanNamesForOwnEntriesAsync(ct);
        var savingsPlans = await db.SavingsPlans.AsNoTracking().OrderBy(p => p.Bulan).ToListAsync(ct);
        var planChecks = await db.PlanChecks.AsNoTracking().OrderBy(c => c.Bulan).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(ct);
        var scenarios = await db.Scenarios.AsNoTracking().OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).ToListAsync(ct);
        var dailyCategories = await db.DailyCategories.AsNoTracking()
            .OrderBy(c => c.Kind).ThenBy(c => c.SortOrder).ThenBy(c => c.NameNormalized).ToListAsync(ct);
        var categoryById = dailyCategories.ToDictionary(c => c.Id);
        var dailyBudgets = await db.DailyCategoryBudgets.AsNoTracking().ToListAsync(ct);
        var legacy = await db.LegacyMonths.AsNoTracking().Include(m => m.Items).OrderBy(m => m.Bulan).ToListAsync(ct);

        var plans = new Dictionary<string, Dictionary<string, long>>();
        foreach (var platform in platforms)
        {
            var cells = manualPlans.Where(p => p.PlatformId == platform.Id).OrderBy(p => p.Bulan).ToList();
            if (cells.Count > 0)
            {
                plans[platform.Name] = cells.ToDictionary(c => c.Bulan.ToString(), c => c.Nominal);
            }
        }

        var document = new BackupDocument(
            1,
            new BackupUser(user.Email, user.Name),
            new BackupSettings(
                settings.SaldoAwal,
                settings.SaldoAwalTabungan,
                settings.TanggalSaldoAwal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                settings.BulanMulaiRencana.ToString(),
                settings.TargetTabunganPerBulan,
                settings.BufferMinimum,
                settings.GajiDefault,
                settings.TanggalBatasGaji,
                settings.MataUang,
                settings.Timezone,
                settings.DailyExpensePlatformId is { } expenseId ? nameById[expenseId] : null,
                settings.DailyIncomePlatformId is { } incomeId ? nameById[incomeId] : null),
            platforms.Select(p => new BackupPlatform(
                p.Name, SnakeCase.From(p.Jenis.ToString()), p.Aliases, p.IsActive, p.SortOrder, p.Warna, p.Catatan, p.TanggalJatuhTempo)).ToList(),
            loans.Select(l => ToBackup(l, nameById)).ToList(),
            plans,
            transactions.Select(t => new BackupTransaction(
                t.Id.ToString(),
                t.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.BulanAnggaran.ToString(),
                nameById[t.PlatformId],
                t.Nominal,
                t.Keterangan,
                t.DailyCategoryId is { } cid ? categoryById[cid].Name : null,
                t.DailyCategoryId is { } kid ? SnakeCase.From(categoryById[kid].Kind.ToString()) : null)).ToList(),
            adjustments.Select(a => new BackupAdjustment(nameById[a.PlatformId], a.Bulan.ToString(), a.Catatan)).ToList(),
            scenarios.Select(s => new BackupScenario(s.Id.ToString(), s.Nama, JsonDocument.Parse(s.Input).RootElement.Clone())).ToList(),
            legacy.ToDictionary(
                m => m.Bulan.ToString(),
                m => new BackupLegacyMonth(
                    m.Status,
                    m.PendapatanBersih,
                    m.PendapatanRumus,
                    m.Needs,
                    m.Items.OrderBy(i => nameById[i.PlatformId], StringComparer.Ordinal).ToDictionary(i => nameById[i.PlatformId], i => i.Nominal),
                    m.TotalCicilan)),
            dailyCategories.Select(c => new BackupDailyCategory(
                SnakeCase.From(c.Kind.ToString()), c.Name, c.Icon, c.Warna, c.SortOrder, c.IsArchived)).ToList(),
            dailyBudgets
                .Select(b => (Budget: b, Category: categoryById[b.CategoryId]))
                .OrderBy(x => x.Category.Kind).ThenBy(x => x.Category.SortOrder).ThenBy(x => x.Category.NameNormalized).ThenBy(x => x.Budget.Bulan)
                .Select(x => new BackupDailyBudget(x.Category.Name, SnakeCase.From(x.Category.Kind.ToString()), x.Budget.Bulan.ToString(), x.Budget.Nominal))
                .ToList(),
            balanceAdjustments.Select(a => new BackupBalanceAdjustment(
                a.Id.ToString(),
                a.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                a.BulanAnggaran.ToString(),
                a.SaldoNyata,
                a.SaldoTercatat,
                a.Selisih,
                a.Catatan,
                a.CreatedAt.ToString("O", CultureInfo.InvariantCulture))).ToList(),
            savingsEntries.Select(e => new BackupSavingsEntry(
                e.Id.ToString(),
                e.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                e.BulanAnggaran.ToString(),
                SnakeCase.From(e.Tipe.ToString()),
                e.Nominal,
                e.Keterangan,
                e.CreatedAt.ToString("O", CultureInfo.InvariantCulture))).ToList(),
            savingsPlans.Select(p => new BackupSavingsPlan(p.Bulan.ToString(), p.Nominal)).ToList(),
            planChecks.Select(c => new BackupPlanCheck(
                c.PlatformId is { } platformId ? nameById[platformId] : null,
                c.Bulan.ToString(),
                c.TransactionId?.ToString(),
                c.SavingsEntryId?.ToString())).ToList(),
            joinPlanEntries.Select(e => new BackupJoinPlanEntry(
                e.Id.ToString(),
                joinPlanNames.GetValueOrDefault(e.JoinPlanId, ""),
                e.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                e.BulanAnggaran.ToString(),
                SnakeCase.From(e.Tipe.ToString()),
                e.Nominal,
                e.Keterangan,
                e.Sistem,
                e.CreatedAt.ToString("O", CultureInfo.InvariantCulture))).ToList());

        var content = JsonSerializer.SerializeToUtf8Bytes(document, Options);
        return new ExportFile(content, "application/json", $"backup-planner-{ExportText.DateStamp(clock.Today)}.json");
    }

    private static BackupLoan ToBackup(Loan l, Dictionary<Guid, string> nameById) => new(
        l.Id.ToString(),
        l.Nama,
        l.Tipe.ToString().ToLowerInvariant(),
        nameById[l.PlatformCairId],
        nameById[l.PlatformCicilanId],
        l.Pokok,
        l.Cair,
        l.BulanCair.ToString(),
        l.Cicilan,
        l.TenorBulan,
        l.BulanCicilanPertama?.ToString(),
        l.TotalKembali,
        l.JadwalKembali?.Select(r => new BackupRepayment(r.Bulan.ToString(), r.Nominal)).ToList(),
        l.Status.ToString().ToLowerInvariant(),
        l.Catatan);

    private sealed record BackupDocument(
        int Version,
        BackupUser User,
        BackupSettings Settings,
        List<BackupPlatform> Platforms,
        List<BackupLoan> Loans,
        Dictionary<string, Dictionary<string, long>> Plans,
        List<BackupTransaction> Transactions,
        List<BackupAdjustment> BillAdjustments,
        List<BackupScenario> Scenarios,
        Dictionary<string, BackupLegacyMonth> Legacy,
        List<BackupDailyCategory> DailyCategories,
        List<BackupDailyBudget> DailyBudgets,
        List<BackupBalanceAdjustment> BalanceAdjustments,
        List<BackupSavingsEntry> SavingsEntries,
        List<BackupSavingsPlan> SavingsPlans,
        List<BackupPlanCheck> PlanChecks,
        List<BackupJoinPlanEntry> JoinPlanEntries);

    private sealed record BackupJoinPlanEntry(
        string Id, string JoinPlanNama, string Tanggal, string BulanAnggaran, string Tipe, long Nominal, string? Keterangan, bool Sistem, string CreatedAt);

    private sealed record BackupUser(string Email, string Name);

    private sealed record BackupSettings(
        long SaldoAwal,
        long SaldoAwalTabungan,
        string TanggalSaldoAwal,
        string BulanMulaiRencana,
        long TargetTabunganPerBulan,
        long BufferMinimum,
        long GajiDefault,
        int TanggalBatasGaji,
        string MataUang,
        string Timezone,
        string? DailyExpensePlatform,
        string? DailyIncomePlatform);

    private sealed record BackupPlatform(string Name, string Jenis, List<string> Aliases, bool IsActive, int SortOrder, string? Warna, string? Catatan, int? TanggalJatuhTempo);

    private sealed record BackupRepayment(string Bulan, long Nominal);

    private sealed record BackupLoan(
        string Id,
        string Nama,
        string Tipe,
        string PlatformCair,
        string PlatformCicilan,
        long? Pokok,
        long Cair,
        string BulanCair,
        long? Cicilan,
        int? TenorBulan,
        string? BulanCicilanPertama,
        long? TotalKembali,
        List<BackupRepayment>? JadwalKembali,
        string Status,
        string? Catatan);

    private sealed record BackupTransaction(
        string Id,
        string Tanggal,
        string BulanAnggaran,
        string Platform,
        long Nominal,
        string? Keterangan,
        string? DailyCategory,
        string? DailyKind);

    private sealed record BackupDailyCategory(string Kind, string Name, string Icon, string Warna, int SortOrder, bool IsArchived);

    private sealed record BackupDailyBudget(string Category, string Kind, string Bulan, long Nominal);

    private sealed record BackupBalanceAdjustment(
        string Id,
        string Tanggal,
        string BulanAnggaran,
        long SaldoNyata,
        long SaldoTercatat,
        long Selisih,
        string? Catatan,
        string CreatedAt);

    private sealed record BackupSavingsEntry(
        string Id, string Tanggal, string BulanAnggaran, string Tipe, long Nominal, string? Keterangan, string CreatedAt);

    private sealed record BackupSavingsPlan(string Bulan, long Nominal);

    private sealed record BackupPlanCheck(string? Platform, string Bulan, string? TransactionId, string? SavingsEntryId);

    private sealed record BackupAdjustment(string Platform, string Bulan, string? Catatan);

    private sealed record BackupScenario(string Id, string Nama, JsonElement Input);

    private sealed record BackupLegacyMonth(
        string Status,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? PendapatanBersih,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PendapatanRumus,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Needs,
        Dictionary<string, long> Cicilan,
        long TotalCicilan);
}
