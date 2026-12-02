using Planner.Domain.Common;
using Planner.Domain.LivingCost;

namespace Planner.Application.LivingCost;

public sealed record LivingCostResponse(
    Guid? DailyPlatformId, LivingPacingDto? Pacing, LivingEstimasiDto? Estimasi, IReadOnlyList<LivingPeringatanDto> Peringatan)
{
    public static LivingCostResponse NotConfigured { get; } = new(null, null, null, []);
}

public sealed record LivingPacingDto(
    YearMonth Bulan, DateOnly PeriodeMulai, DateOnly PeriodeSelesai, int HariPeriode, int HariBerjalan, int HariTersisa,
    long Rencana, long Terpakai, long Seharusnya, long Selisih, long JatahPerHari, long JatahPerMinggu,
    long SisaJatah, long SisaJatahPerHariRencana, long SisaJatahPerHari,
    long SaldoSekarang, long TagihanBelumDibayar, long SetoranBelum, long SaldoTersedia, bool DibatasiSaldo, long ProyeksiAkhirPeriode)
{
    public static LivingPacingDto From(PacingResult p) => new(
        p.Bulan, p.PeriodeMulai, p.PeriodeSelesai, p.HariPeriode, p.HariBerjalan, p.HariTersisa,
        p.Rencana, p.Terpakai, p.Seharusnya, p.Selisih, p.JatahPerHari, p.JatahPerMinggu,
        p.SisaJatah, p.SisaJatahPerHariRencana, p.SisaJatahPerHari,
        p.SaldoSekarang, p.TagihanBelumDibayar, p.SetoranBelum, p.SaldoTersedia, p.DibatasiSaldo, p.ProyeksiAkhirPeriode);
}

public sealed record LivingEstimasiBulanDto(YearMonth Bulan, DateOnly PeriodeMulai, DateOnly PeriodeSelesai, long Realisasi, long Rencana);

public sealed record LivingEstimasiDto(
    long RataRata, int JumlahBulan, LivingTren Tren, long RencanaBulanIni, long SelisihVsRencana, IReadOnlyList<LivingEstimasiBulanDto> Bulan)
{
    public static LivingEstimasiDto From(EstimasiResult e) => new(
        e.RataRata, e.JumlahBulan, e.Tren, e.RencanaBulanIni, e.SelisihVsRencana,
        e.Bulan.Select(b => new LivingEstimasiBulanDto(b.Bulan, b.PeriodeMulai, b.PeriodeSelesai, b.Realisasi, b.Rencana)).ToList());
}

public sealed record LivingPeringatanDto(
    YearMonth Bulan, long Masuk, long KeluarNonHidup, long SetoranTabungan, long SisaUntukHidup, long Estimasi, long Kurang)
{
    public static LivingPeringatanDto From(PeringatanItem p) =>
        new(p.Bulan, p.Masuk, p.KeluarNonHidup, p.SetoranTabungan, p.SisaUntukHidup, p.Estimasi, p.Kurang);
}
