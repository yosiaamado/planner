using Planner.Domain.Common;
using Planner.Domain.Plans;

namespace Planner.Domain.Calculation;

public enum StatusRencanaLevel
{
    SangatOnTrack,
    OnTrack,
    Waspada,
    Melenceng,
    KeluarJalur,
}

public sealed record OverdueCandidate(
    Guid PlatformId, string Name, Jenis Jenis, int TanggalJatuhTempo, long Rencana, long Realisasi, bool Paid);

public sealed record OverdueItem(
    Guid PlatformId, string Name, Jenis Jenis, DateOnly JatuhTempo, long Rencana, long Realisasi, long Sisa, RencanaStatus Status);

public sealed record StatusRencanaResult(
    StatusRencanaLevel Level,
    StatusRencanaLevel LevelDasar,
    decimal Persen,
    long Selisih,
    long AsetProyeksi,
    long AsetRencana,
    long SaldoProyeksi,
    long KeluarRencana,
    IReadOnlyList<OverdueItem> Terlambat,
    long TotalTerlambat);

public static class StatusRencanaCalculator
{
    private const decimal MaxPersen = 999.9m;

    public static StatusRencanaResult Compute(
        MonthResult rencana, MonthResult proyeksi, IReadOnlyList<OverdueCandidate> candidates, DateOnly today)
    {
        var basis = Math.Max(rencana.Keluar, 1);
        var selisih = proyeksi.TotalAset - rencana.TotalAset;
        var persen = Math.Clamp(Math.Round(selisih * 100m / basis, 1, MidpointRounding.AwayFromZero), -MaxPersen, MaxPersen);
        var dasar = persen >= 10 ? 0 : persen >= -5 ? 1 : persen >= -20 ? 2 : 3;

        var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        var overdue = new List<OverdueItem>();
        foreach (var c in candidates)
        {
            if (c.Jenis is not (Jenis.PengeluaranRutin or Jenis.CicilanUtang) || c.Rencana <= 0)
            {
                continue;
            }

            var due = Math.Min(c.TanggalJatuhTempo, daysInMonth);
            if (due >= today.Day)
            {
                continue;
            }

            var evaluation = RencanaStatusCalculator.Evaluate(c.Rencana, c.Realisasi, c.Paid);
            if (evaluation is { Status: RencanaStatus.Belum or RencanaStatus.Sebagian })
            {
                overdue.Add(new OverdueItem(
                    c.PlatformId, c.Name, c.Jenis, new DateOnly(today.Year, today.Month, due), c.Rencana, c.Realisasi, evaluation.Sisa, evaluation.Status));
            }
        }

        overdue = overdue.OrderBy(o => o.JatuhTempo).ThenBy(o => o.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var total = overdue.Sum(o => o.Sisa);
        var penalty = overdue.Count == 0 ? 0 : (overdue.Count >= 3 || total * 5 > basis) ? 2 : 1;
        var negative = proyeksi.Saldo < 0;
        var level = negative ? StatusRencanaLevel.KeluarJalur : (StatusRencanaLevel)Math.Min(dasar + penalty, 3);
        var levelDasar = negative ? StatusRencanaLevel.KeluarJalur : (StatusRencanaLevel)dasar;
        return new StatusRencanaResult(
            level, levelDasar, persen, selisih, proyeksi.TotalAset, rencana.TotalAset, proyeksi.Saldo, rencana.Keluar, overdue, total);
    }
}
