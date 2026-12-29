using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.Application.Auth;

public sealed class AccountProvisioner(IAppDbContext db, IAppClock clock) : IApplicationService
{
    private static readonly (string Name, Jenis Jenis)[] StarterPlatforms =
    [
        ("Gaji", Jenis.Pemasukan),
        ("Pemasukan lain", Jenis.PemasukanTambahan),
        ("Kos", Jenis.PengeluaranRutin),
        ("Biaya hidup", Jenis.PengeluaranRutin),
        ("Pengeluaran lain", Jenis.PengeluaranRutin),
    ];

    // Only stages rows: the caller's single SaveChanges commits user, starter data and session atomically.
    // Daily links stay null so the resolver auto-picks "Biaya hidup" and "Pemasukan lain".
    public void Provision(Guid userId)
    {
        var now = clock.Now;
        db.Platforms.AddRange(StarterPlatforms.Select((p, i) => new Platform
        {
            UserId = userId,
            Name = p.Name,
            NameNormalized = QueryParsing.NormalizeName(p.Name),
            Jenis = p.Jenis,
            SortOrder = i + 1,
            CreatedAt = now,
            UpdatedAt = now,
        }));
        db.Settings.Add(new UserSettings
        {
            UserId = userId,
            TanggalSaldoAwal = clock.Today,
            BulanMulaiRencana = PaydayPeriod.MonthOf(clock.Today, UserSettings.DefaultTanggalBatasGaji),
        });
        db.DailyCategories.AddRange(DailyCategoryDefaults.BuildSeed(userId, now));
    }
}
