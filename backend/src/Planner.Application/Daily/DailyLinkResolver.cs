using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Daily;

public sealed record DailyLinkInfo(Guid PlatformId, string Name, Jenis Jenis, bool Persisted);

public sealed record DailyLinksResult(DailyLinkInfo? Expense, DailyLinkInfo? Income);

public sealed class DailyLinkResolver(IAppDbContext db, IAppClock clock, BudgetCycle cycle) : IApplicationService
{
    private const string BiayaHidup = "biaya hidup";
    private const string PemasukanLain = "pemasukan lain";

    public async Task<DailyLinksResult> GetAsync(CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        return new DailyLinksResult(
            await InfoAsync(DailyKind.Expense, settings?.DailyExpensePlatformId, ct),
            await InfoAsync(DailyKind.Income, settings?.DailyIncomePlatformId, ct));
    }

    public async Task<(Guid? Expense, Guid? Income)> GetPersistedAsync(CancellationToken ct)
    {
        var persisted = await db.Settings.AsNoTracking()
            .Select(s => new { s.DailyExpensePlatformId, s.DailyIncomePlatformId })
            .FirstOrDefaultAsync(ct);
        return (persisted?.DailyExpensePlatformId, persisted?.DailyIncomePlatformId);
    }

    // The caller saves; the auto-picked link is written to the tracked settings row so it lands in the same SaveChanges.
    public async Task<Platform> ResolveForWriteAsync(DailyKind kind, CancellationToken ct)
    {
        var settings = await db.Settings.FirstOrDefaultAsync(ct);
        var stored = Stored(settings, kind);
        if (stored is { } id)
        {
            var linked = await db.Platforms.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (linked is not null)
            {
                return linked;
            }
        }

        var picked = await Candidates(kind).FirstOrDefaultAsync(ct)
            ?? throw new DomainException(
                ErrorCodes.DailyPlatformNotSet,
                kind == DailyKind.Expense
                    ? "Belum ada platform pengeluaran rutin untuk Daily Budget."
                    : "Belum ada platform pemasukan untuk Daily Budget.",
                new Dictionary<string, object?> { ["kind"] = SnakeCase.From(kind.ToString()) });

        if (settings is null)
        {
            settings = new UserSettings { UserId = picked.UserId, TanggalSaldoAwal = clock.Today, BulanMulaiRencana = await cycle.CurrentMonthAsync(ct) };
            db.Settings.Add(settings);
        }

        if (kind == DailyKind.Expense)
        {
            settings.DailyExpensePlatformId = picked.Id;
        }
        else
        {
            settings.DailyIncomePlatformId = picked.Id;
        }

        return picked;
    }

    private static Guid? Stored(UserSettings? settings, DailyKind kind) =>
        kind == DailyKind.Expense ? settings?.DailyExpensePlatformId : settings?.DailyIncomePlatformId;

    private async Task<DailyLinkInfo?> InfoAsync(DailyKind kind, Guid? stored, CancellationToken ct)
    {
        if (stored is { } id)
        {
            var linked = await db.Platforms.AsNoTracking().Where(p => p.Id == id).FirstOrDefaultAsync(ct);
            if (linked is not null)
            {
                return new DailyLinkInfo(linked.Id, linked.Name, linked.Jenis, true);
            }
        }

        var picked = await Candidates(kind).AsNoTracking().FirstOrDefaultAsync(ct);
        return picked is null ? null : new DailyLinkInfo(picked.Id, picked.Name, picked.Jenis, false);
    }

    private IQueryable<Platform> Candidates(DailyKind kind) => kind == DailyKind.Expense
        ? db.Platforms.Where(p => p.IsActive && p.Jenis == Jenis.PengeluaranRutin)
            .OrderBy(p => p.NameNormalized == BiayaHidup ? 0 : 1).ThenBy(p => p.SortOrder).ThenBy(p => p.Name)
        : db.Platforms.Where(p => p.IsActive && (p.Jenis == Jenis.PemasukanTambahan || p.Jenis == Jenis.Pemasukan))
            .OrderBy(p => p.Jenis == Jenis.PemasukanTambahan ? 0 : 1)
            .ThenBy(p => p.NameNormalized == PemasukanLain ? 0 : 1).ThenBy(p => p.SortOrder).ThenBy(p => p.Name);
}
