using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Application.Common;
using Planner.Application.Export;
using Planner.Application.Transactions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.Application.BalanceAdjustments;

public sealed class BalanceAdjustmentService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, RecordedBalanceCalculator balance) : IApplicationService
{
    public async Task<IReadOnlyList<BalanceAdjustmentDto>> ListAsync(CancellationToken ct)
    {
        var items = await db.BalanceAdjustments.AsNoTracking().ToListAsync(ct);
        if (items.Count == 0)
        {
            return [];
        }

        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        var cutoff = settings?.TanggalSaldoAwal ?? clock.Today;
        var saldoAwal = settings?.SaldoAwal ?? 0;

        var perDay = await (from t in db.Transactions.AsNoTracking()
                            join p in db.Platforms.AsNoTracking() on t.PlatformId equals p.Id
                            where t.Tanggal > cutoff
                            group t.Nominal by new { t.Tanggal, p.Jenis } into g
                            select new { g.Key.Tanggal, g.Key.Jenis, Sum = g.Sum() })
            .ToListAsync(ct);
        var signedByDay = perDay
            .GroupBy(x => x.Tanggal)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Jenis.IsIncome() ? x.Sum : -x.Sum));
        var savingsPerDay = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tanggal > cutoff)
            .GroupBy(e => e.Tanggal)
            .Select(g => new { g.Key, Sum = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal) })
            .ToListAsync(ct);
        foreach (var day in savingsPerDay)
        {
            signedByDay[day.Key] = signedByDay.GetValueOrDefault(day.Key) - day.Sum;
        }

        var joinPlanPerDay = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => e.Tanggal > cutoff)
            .GroupBy(e => e.Tanggal)
            .Select(g => new { g.Key, Sum = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal) })
            .ToListAsync(ct);
        foreach (var day in joinPlanPerDay)
        {
            signedByDay[day.Key] = signedByDay.GetValueOrDefault(day.Key) - day.Sum;
        }

        var dayKeys = signedByDay.Keys.Order().ToArray();
        var dayPrefix = new long[dayKeys.Length + 1];
        for (var i = 0; i < dayKeys.Length; i++)
        {
            dayPrefix[i + 1] = dayPrefix[i] + signedByDay[dayKeys[i]];
        }

        // Fenwick tree over creation rank: an adjustment counts only the earlier-created ones dated on or before it.
        var rankOf = items.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select((a, index) => (a.Id, Rank: index + 1)).ToDictionary(x => x.Id, x => x.Rank);
        var tree = new long[items.Count + 1];
        var current = new Dictionary<Guid, long>(items.Count);
        foreach (var group in items.OrderBy(a => a.Tanggal).GroupBy(a => a.Tanggal))
        {
            foreach (var b in group.Where(b => b.Tanggal > cutoff))
            {
                for (var r = rankOf[b.Id]; r <= items.Count; r += r & -r)
                {
                    tree[r] += b.Selisih;
                }
            }

            var upTo = Array.BinarySearch(dayKeys, group.Key);
            var dayCount = upTo >= 0 ? upTo + 1 : ~upTo;
            foreach (var a in group)
            {
                long earlier = 0;
                for (var r = rankOf[a.Id] - 1; r > 0; r -= r & -r)
                {
                    earlier += tree[r];
                }

                current[a.Id] = saldoAwal + dayPrefix[dayCount] + earlier;
            }
        }

        return items
            .OrderByDescending(a => a.Tanggal).ThenByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Select(a => ToDto(a, current[a.Id], current[a.Id] != a.SaldoTercatat))
            .ToList();
    }

    public async Task<BalanceAdjustmentPreviewDto> PreviewAsync(DateOnly? tanggal, long? saldoNyata, CancellationToken ct)
    {
        if (tanggal is null)
        {
            throw QueryParsing.Invalid("tanggal", "Tanggal wajib diisi.");
        }

        if (!TransactionRules.InRange(tanggal))
        {
            throw QueryParsing.Invalid("tanggal", "Tanggal di luar rentang yang diizinkan.");
        }

        if (saldoNyata is { } s && (s < -BalanceAdjustmentRules.MaxSaldo || s > BalanceAdjustmentRules.MaxSaldo))
        {
            throw QueryParsing.Invalid("saldoNyata", "Saldo nyata di luar rentang yang diizinkan.");
        }

        var (batasGaji, last) = await EnsureDateAllowedAsync(tanggal.Value, ct);
        var tercatat = await balance.AtAsync(tanggal.Value, ct);
        return new BalanceAdjustmentPreviewDto(
            tanggal.Value,
            PaydayPeriod.MonthOf(tanggal.Value, batasGaji),
            tercatat,
            saldoNyata,
            saldoNyata - tercatat,
            last);
    }

    public async Task<BalanceAdjustmentDto> CreateAsync(CreateBalanceAdjustmentRequest request, CancellationToken ct)
    {
        var tanggal = request.Tanggal!.Value;
        var saldoNyata = request.SaldoNyata!.Value;
        var (batasGaji, _) = await EnsureDateAllowedAsync(tanggal, ct);
        if (await db.BalanceAdjustments.CountAsync(ct) >= BalanceAdjustmentRules.MaxPerUser)
        {
            throw new DomainException(
                ErrorCodes.BalanceAdjustmentLimit, "Batas 500 penyesuaian tercapai. Hapus yang lama dulu.");
        }

        var tercatat = await balance.AtAsync(tanggal, ct);
        var adjustment = new BalanceAdjustment
        {
            UserId = currentUser.UserId,
            Tanggal = tanggal,
            SaldoNyata = saldoNyata,
            SaldoTercatat = tercatat,
            Selisih = saldoNyata - tercatat,
            BulanAnggaran = PaydayPeriod.MonthOf(tanggal, batasGaji),
            Catatan = string.IsNullOrWhiteSpace(request.Catatan) ? null : request.Catatan.Trim(),
            CreatedAt = clock.Now,
        };
        db.BalanceAdjustments.Add(adjustment);
        await db.SaveChangesAsync(ct);
        return ToDto(adjustment, tercatat, false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var adjustment = await db.BalanceAdjustments.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException();
        db.BalanceAdjustments.Remove(adjustment);
        await db.SaveChangesAsync(ct);
    }

    private async Task<(int BatasGaji, DateOnly? Last)> EnsureDateAllowedAsync(DateOnly tanggal, CancellationToken ct)
    {
        if (tanggal > clock.Today)
        {
            throw QueryParsing.Invalid("tanggal", "Tanggal tidak boleh di masa depan.");
        }

        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null && tanggal <= settings.TanggalSaldoAwal)
        {
            throw new DomainException(
                ErrorCodes.BalanceAdjustmentBeforeStart,
                $"Tanggal harus setelah tanggal saldo awal ({MarkdownFormat.Date(settings.TanggalSaldoAwal)}).",
                new Dictionary<string, object?> { ["tanggalSaldoAwal"] = Iso(settings.TanggalSaldoAwal) });
        }

        var last = await db.BalanceAdjustments.AsNoTracking().MaxAsync(a => (DateOnly?)a.Tanggal, ct);
        if (last is { } l && tanggal < l)
        {
            throw new DomainException(
                ErrorCodes.BalanceAdjustmentOutOfOrder,
                $"Hapus penyesuaian tanggal {MarkdownFormat.Date(l)} dulu untuk menyesuaikan tanggal sebelumnya.",
                new Dictionary<string, object?> { ["tanggalTerakhir"] = Iso(l) });
        }

        return (settings?.TanggalBatasGaji ?? UserSettings.DefaultTanggalBatasGaji, last);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static BalanceAdjustmentDto ToDto(BalanceAdjustment a, long tercatatSaatIni, bool perluDitinjau) => new(
        a.Id, a.Tanggal, a.BulanAnggaran, a.SaldoNyata, a.SaldoTercatat, a.Selisih, a.Catatan,
        JakartaTime.ToLocal(a.CreatedAt), tercatatSaatIni, perluDitinjau);
}
