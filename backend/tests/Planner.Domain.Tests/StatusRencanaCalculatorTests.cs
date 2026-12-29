using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Plans;

namespace Planner.Domain.Tests;

public class StatusRencanaCalculatorTests
{
    private static readonly YearMonth Dec = new(2026, 12);
    private static readonly DateOnly Today = new(2026, 12, 10);
    private static readonly Guid Kredivo = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    private static MonthResult Month(long keluar, long totalAset, long saldo) => new(
        Dec, 0, keluar, 0, saldo, 0, 0, 0, 0, MonthStatus.Aman, new Dictionary<Jenis, long>(), new Dictionary<Guid, long>(), 0, 0, 0, totalAset);

    private static StatusRencanaResult Compute(
        long selisih, long keluar = 10_000_000, long saldoProyeksi = 5_000_000, OverdueCandidate[]? candidates = null) =>
        StatusRencanaCalculator.Compute(Month(keluar, 20_000_000, 20_000_000), Month(keluar, 20_000_000 + selisih, saldoProyeksi), candidates ?? [], Today);

    private static OverdueCandidate Overdue(long rencana, int due = 5, long realisasi = 0, bool paid = false, string name = "Kredivo", Guid? id = null) =>
        new(id ?? Kredivo, name, Jenis.CicilanUtang, Dec, due, rencana, realisasi, paid);

    [Theory]
    [InlineData(0, StatusRencanaLevel.OnTrack, 0.0)]
    [InlineData(1_000_000, StatusRencanaLevel.SangatOnTrack, 10.0)]
    [InlineData(-500_000, StatusRencanaLevel.OnTrack, -5.0)]
    [InlineData(-600_000, StatusRencanaLevel.Waspada, -6.0)]
    [InlineData(-2_000_000, StatusRencanaLevel.Waspada, -20.0)]
    [InlineData(-2_500_000, StatusRencanaLevel.Melenceng, -25.0)]
    public void Thresholds(long selisih, StatusRencanaLevel level, double persen)
    {
        var result = Compute(selisih);

        result.Level.Should().Be(level);
        result.LevelDasar.Should().Be(level);
        result.Persen.Should().Be((decimal)persen);
    }

    [Fact]
    public void OverduePenalty()
    {
        Compute(0, candidates: [Overdue(1_000_000)]).Level.Should().Be(StatusRencanaLevel.Waspada);
        Compute(0, candidates: [Overdue(1_000_000)]).LevelDasar.Should().Be(StatusRencanaLevel.OnTrack);
        Compute(0, candidates: [Overdue(100_000, id: Guid.NewGuid(), name: "A"), Overdue(100_000, id: Guid.NewGuid(), name: "B"), Overdue(100_000, id: Guid.NewGuid(), name: "C")])
            .Level.Should().Be(StatusRencanaLevel.Melenceng);
        Compute(0, candidates: [Overdue(2_500_000)]).Level.Should().Be(StatusRencanaLevel.Melenceng);
        Compute(-3_000_000, candidates: [Overdue(1_000_000)]).Level.Should().Be(StatusRencanaLevel.Melenceng);
        Compute(0, candidates: [Overdue(1_000_000, due: 10)]).Terlambat.Should().BeEmpty();
        Compute(0, candidates: [Overdue(1_000_000, paid: true)]).Terlambat.Should().BeEmpty();
        Compute(0, candidates: [Overdue(1_000_000, realisasi: 1_000_000)]).Terlambat.Should().BeEmpty();
        Compute(0, candidates: [Overdue(0)]).Terlambat.Should().BeEmpty();
    }

    [Fact]
    public void Overdue_DueDayBeyondMonthEnd_ClampedAndSorted()
    {
        var february = new DateOnly(2027, 2, 28);
        var result = StatusRencanaCalculator.Compute(
            Month(10_000_000, 1, 1),
            Month(10_000_000, 1, 1),
            [Overdue(1_000_000, due: 31) with { Bulan = new YearMonth(2027, 2) }],
            february);
        result.Terlambat.Should().BeEmpty();

        var sorted = Compute(0, candidates: [Overdue(1, due: 8, name: "Zeta", id: Guid.NewGuid()), Overdue(1, due: 3, name: "Beta", id: Guid.NewGuid()), Overdue(1, due: 3, name: "Alfa", id: Guid.NewGuid())]);
        sorted.Terlambat.Select(t => t.Name).Should().Equal("Alfa", "Beta", "Zeta");
        sorted.Terlambat[0].JatuhTempo.Should().Be(new DateOnly(2026, 12, 3));
        sorted.TotalTerlambat.Should().Be(3);
    }

    [Fact]
    public void Overdue_AfterPaydayBeforeMonthEnd_UsesTheBillsOwnMonth()
    {
        var candidates = new[] { Overdue(1_000_000, due: 5), Overdue(2_000_000, due: 30), Overdue(3_000_000, due: 5) with { Bulan = new YearMonth(2027, 1) } };

        var result = StatusRencanaCalculator.Compute(Month(10_000_000, 1, 1), Month(10_000_000, 1, 1), candidates, new DateOnly(2026, 12, 29));

        result.Terlambat.Should().ContainSingle().Which.JatuhTempo.Should().Be(new DateOnly(2026, 12, 5));
    }

    [Fact]
    public void NegativeProjectedSaldo_KeluarJalur()
    {
        var result = Compute(0, saldoProyeksi: -1);

        result.Level.Should().Be(StatusRencanaLevel.KeluarJalur);
        result.LevelDasar.Should().Be(StatusRencanaLevel.KeluarJalur);
    }

    [Fact]
    public void ZeroPlannedKeluar_Clamped()
    {
        var result = Compute(50_000, keluar: 0);

        result.Persen.Should().Be(999.9m);
        result.Level.Should().Be(StatusRencanaLevel.SangatOnTrack);
    }
}
