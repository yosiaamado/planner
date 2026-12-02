using Planner.Domain.Common;

namespace Planner.Domain.LivingCost;

public enum LivingTren
{
    Naik,
    Turun,
    Stabil,
}

public sealed record PacingInput(
    DateOnly Today, int TanggalBatasGaji, long Rencana, long Terpakai, long SaldoSekarang, long TagihanBelumDibayar, long SetoranBelum);

public sealed record PacingResult(
    YearMonth Bulan, DateOnly PeriodeMulai, DateOnly PeriodeSelesai, int HariPeriode, int HariBerjalan, int HariTersisa,
    long Rencana, long Terpakai, long Seharusnya, long Selisih, long JatahPerHari, long JatahPerMinggu,
    long SisaJatah, long SisaJatahPerHariRencana, long SisaJatahPerHari,
    long SaldoSekarang, long TagihanBelumDibayar, long SetoranBelum, long SaldoTersedia, bool DibatasiSaldo, long ProyeksiAkhirPeriode);

public sealed record DailySpend(DateOnly Tanggal, long Nominal);

public sealed record EstimasiPeriode(YearMonth Bulan, DateOnly PeriodeMulai, DateOnly PeriodeSelesai, long Realisasi, long Rencana);

public sealed record EstimasiResult(
    long RataRata, int JumlahBulan, LivingTren Tren, long RencanaBulanIni, long SelisihVsRencana, IReadOnlyList<EstimasiPeriode> Bulan);

public sealed record MonthOutlook(YearMonth Bulan, long Masuk, long Keluar, long KeluarHidup, long MutasiTabungan);

public sealed record PeringatanItem(
    YearMonth Bulan, long Masuk, long KeluarNonHidup, long SetoranTabungan, long SisaUntukHidup, long Estimasi, long Kurang);

public static class LivingCostCalculator
{
    public const int EstimasiPeriods = 3;
    private const int TrenThresholdPercent = 5;

    public static PacingResult Pacing(PacingInput i)
    {
        var bulan = PaydayPeriod.MonthOf(i.Today, i.TanggalBatasGaji);
        var (mulai, selesai) = PaydayPeriod.For(bulan, i.TanggalBatasGaji);
        var hariPeriode = selesai.DayNumber - mulai.DayNumber + 1;
        var hariBerjalan = i.Today.DayNumber - mulai.DayNumber + 1;
        var hariTersisa = selesai.DayNumber - i.Today.DayNumber + 1;

        var seharusnya = i.Rencana * hariBerjalan / hariPeriode;
        var sisaJatah = i.Rencana - i.Terpakai;
        var sisaPositif = Math.Max(0, sisaJatah);
        var sisaPerHariRencana = sisaPositif / hariTersisa;
        var saldoTersedia = i.SaldoSekarang - i.TagihanBelumDibayar - i.SetoranBelum;
        var sisaPerHari = Math.Min(sisaPerHariRencana, Math.Max(0, saldoTersedia) / hariTersisa);

        return new PacingResult(
            bulan, mulai, selesai, hariPeriode, hariBerjalan, hariTersisa,
            i.Rencana, i.Terpakai, seharusnya, seharusnya - i.Terpakai, i.Rencana / hariPeriode, i.Rencana * 7 / hariPeriode,
            sisaJatah, sisaPerHariRencana, sisaPerHari,
            i.SaldoSekarang, i.TagihanBelumDibayar, i.SetoranBelum, saldoTersedia, saldoTersedia < sisaPositif, saldoTersedia - sisaPositif);
    }

    public static EstimasiResult? Estimasi(
        YearMonth pacingBulan, int tanggalBatasGaji, long rencanaBulanIni, DateOnly? firstTransaction,
        IReadOnlyList<DailySpend> spends, IReadOnlyDictionary<YearMonth, long> rencanaByMonth)
    {
        if (firstTransaction is not { } first)
        {
            return null;
        }

        var periods = new List<EstimasiPeriode>();
        for (var back = EstimasiPeriods; back >= 1; back--)
        {
            var bulan = pacingBulan.AddMonths(-back);
            var (mulai, selesai) = PaydayPeriod.For(bulan, tanggalBatasGaji);
            if (selesai < first)
            {
                continue;
            }

            var realisasi = spends.Where(s => s.Tanggal >= mulai && s.Tanggal <= selesai).Sum(s => s.Nominal);
            periods.Add(new EstimasiPeriode(bulan, mulai, selesai, realisasi, rencanaByMonth.GetValueOrDefault(bulan)));
        }

        if (periods.Count == 0)
        {
            return null;
        }

        var rataRata = (long)Math.Round((decimal)periods.Sum(p => p.Realisasi) / periods.Count, MidpointRounding.AwayFromZero);
        return new EstimasiResult(rataRata, periods.Count, Tren(periods), rencanaBulanIni, rencanaBulanIni - rataRata, periods);
    }

    public static IReadOnlyList<PeringatanItem> Peringatan(IEnumerable<MonthOutlook> months, long estimasi) =>
        months
            .Select(m =>
            {
                var keluarNonHidup = m.Keluar - m.KeluarHidup;
                var sisa = m.Masuk - keluarNonHidup - m.MutasiTabungan;
                return new PeringatanItem(m.Bulan, m.Masuk, keluarNonHidup, m.MutasiTabungan, sisa, estimasi, estimasi - sisa);
            })
            .Where(p => p.SisaUntukHidup < estimasi)
            .ToList();

    private static LivingTren Tren(List<EstimasiPeriode> periods)
    {
        if (periods.Count < 2)
        {
            return LivingTren.Stabil;
        }

        var oldest = periods[0].Realisasi;
        var diff = periods[^1].Realisasi - oldest;
        if (diff * 100 > oldest * TrenThresholdPercent)
        {
            return LivingTren.Naik;
        }

        return diff * 100 < -oldest * TrenThresholdPercent ? LivingTren.Turun : LivingTren.Stabil;
    }
}
