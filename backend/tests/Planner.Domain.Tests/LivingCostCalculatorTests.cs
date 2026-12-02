using Planner.Domain.Common;
using Planner.Domain.LivingCost;

namespace Planner.Domain.Tests;

public class LivingCostCalculatorTests
{
    private static PacingInput Input(long terpakai) =>
        new(new DateOnly(2026, 12, 3), 25, 3_000_000, terpakai, 5_000_000, 4_000_000, 0);

    private static readonly YearMonth Dec = YearMonth.Parse("2026-12");

    [Fact]
    public void Pacing_GoldenCase()
    {
        var p = LivingCostCalculator.Pacing(Input(1_200_000));

        p.Bulan.Should().Be(Dec);
        (p.PeriodeMulai, p.PeriodeSelesai).Should().Be((new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 24)));
        (p.HariPeriode, p.HariBerjalan, p.HariTersisa).Should().Be((30, 9, 22));
        (p.Seharusnya, p.Selisih).Should().Be((900_000, -300_000));
        (p.JatahPerHari, p.JatahPerMinggu).Should().Be((100_000, 700_000));
        (p.SisaJatah, p.SisaJatahPerHariRencana, p.SisaJatahPerHari).Should().Be((1_800_000, 81_818, 45_454));
        p.SaldoTersedia.Should().Be(1_000_000);
        p.DibatasiSaldo.Should().BeTrue();
        p.ProyeksiAkhirPeriode.Should().Be(-800_000);
    }

    [Fact]
    public void Pacing_Overspent()
    {
        var p = LivingCostCalculator.Pacing(Input(3_200_000));

        p.SisaJatah.Should().Be(-200_000);
        (p.SisaJatahPerHariRencana, p.SisaJatahPerHari).Should().Be((0, 0));
        p.DibatasiSaldo.Should().BeFalse();
        p.ProyeksiAkhirPeriode.Should().Be(1_000_000);
    }

    private static DailySpend[] Spends(long sep, long okt, long nov) =>
        [new(new DateOnly(2026, 9, 1), sep), new(new DateOnly(2026, 10, 1), okt), new(new DateOnly(2026, 11, 1), nov)];

    private static readonly Dictionary<YearMonth, long> Plans = new()
    {
        [YearMonth.Parse("2026-09")] = 3_000_000, [YearMonth.Parse("2026-10")] = 3_000_000, [YearMonth.Parse("2026-11")] = 3_000_000,
    };

    [Fact]
    public void Estimasi_GoldenCase()
    {
        var e = LivingCostCalculator.Estimasi(Dec, 25, 3_000_000, new DateOnly(2026, 8, 26), Spends(2_600_000, 3_100_000, 2_900_000), Plans)!;

        e.RataRata.Should().Be(2_866_667);
        e.JumlahBulan.Should().Be(3);
        e.Tren.Should().Be(LivingTren.Naik);
        e.SelisihVsRencana.Should().Be(133_333);
        e.Bulan.Select(b => b.Realisasi).Should().Equal(2_600_000, 3_100_000, 2_900_000);
        e.Bulan[0].Rencana.Should().Be(3_000_000);
    }

    [Fact]
    public void Estimasi_PartialHistory()
    {
        var partial = LivingCostCalculator.Estimasi(Dec, 25, 3_000_000, new DateOnly(2026, 11, 1), Spends(0, 0, 2_900_000), Plans)!;

        partial.JumlahBulan.Should().Be(1);
        partial.RataRata.Should().Be(2_900_000);
        partial.Tren.Should().Be(LivingTren.Stabil);
        LivingCostCalculator.Estimasi(Dec, 25, 3_000_000, null, [], Plans).Should().BeNull();
    }

    [Fact]
    public void Estimasi_TrenTurunAndThresholdBoundary()
    {
        LivingCostCalculator.Estimasi(Dec, 25, 0, new DateOnly(2026, 8, 26), Spends(3_000_000, 2_000_000, 2_000_000), Plans)!
            .Tren.Should().Be(LivingTren.Turun);
        LivingCostCalculator.Estimasi(Dec, 25, 0, new DateOnly(2026, 8, 26), Spends(2_000_000, 2_000_000, 2_100_000), Plans)!
            .Tren.Should().Be(LivingTren.Stabil);
    }

    [Fact]
    public void Peringatan_GoldenCase()
    {
        MonthOutlook[] months =
        [
            new(YearMonth.Parse("2027-01"), 10_000_000, 7_500_000, 3_000_000, 3_000_000),
            new(YearMonth.Parse("2027-02"), 10_366_667, 4_500_000, 0, 3_000_000),
        ];

        var result = LivingCostCalculator.Peringatan(months, 2_866_667);

        var item = result.Should().ContainSingle().Subject;
        item.Bulan.Should().Be(YearMonth.Parse("2027-01"));
        (item.KeluarNonHidup, item.SisaUntukHidup, item.Kurang).Should().Be((4_500_000, 2_500_000, 366_667));
    }
}
