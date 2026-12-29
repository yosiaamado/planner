using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Plans;

namespace Planner.Domain.Tests;

public class StatusRencanaBoundaryTests
{
    private static readonly YearMonth Dec = new(2026, 12);
    private static readonly DateOnly Today = new(2026, 12, 10);

    private static MonthResult Month(long keluar, long totalAset, long saldo) => new(
        Dec, 0, keluar, 0, saldo, 0, 0, 0, 0, MonthStatus.Aman, new Dictionary<Jenis, long>(), new Dictionary<Guid, long>(), 0, 0, 0, totalAset);

    private static StatusRencanaResult Compute(long selisih, long saldoProyeksi = 5_000_000, params OverdueCandidate[] candidates) =>
        StatusRencanaCalculator.Compute(Month(10_000_000, 20_000_000, 20_000_000), Month(10_000_000, 20_000_000 + selisih, saldoProyeksi), candidates, Today);

    private static OverdueCandidate Overdue(long rencana, long realisasi = 0, string name = "Kredivo") =>
        new(Guid.NewGuid(), name, Jenis.CicilanUtang, Dec, 5, rencana, realisasi, false);

    // Level uses the persen rounded to 1 decimal (AwayFromZero), so values just inside/outside a boundary round onto it.
    [Theory]
    [InlineData(999_999, StatusRencanaLevel.SangatOnTrack, 10.0)]
    [InlineData(994_999, StatusRencanaLevel.OnTrack, 9.9)]
    [InlineData(-504_999, StatusRencanaLevel.OnTrack, -5.0)]
    [InlineData(-505_000, StatusRencanaLevel.Waspada, -5.1)]
    [InlineData(-2_004_999, StatusRencanaLevel.Waspada, -20.0)]
    [InlineData(-2_005_000, StatusRencanaLevel.Melenceng, -20.1)]
    public void RoundedPersenDecidesBoundary(long selisih, StatusRencanaLevel level, double persen)
    {
        var result = Compute(selisih);

        result.Persen.Should().Be((decimal)persen);
        result.Level.Should().Be(level);
    }

    [Fact]
    public void LargeNegativeSelisih_ClampedToMinus999()
    {
        Compute(-500_000_000).Persen.Should().Be(-999.9m);
    }

    [Fact]
    public void ProjectedSaldoExactlyZero_IsNotKeluarJalur()
    {
        Compute(0, saldoProyeksi: 0).Level.Should().Be(StatusRencanaLevel.OnTrack);
    }

    [Fact]
    public void OverduePenalty_CountAndShareBoundaries()
    {
        Compute(0, 5_000_000, Overdue(2_000_000)).Level.Should().Be(StatusRencanaLevel.Waspada, "sisa is exactly 20% of keluar");
        Compute(0, 5_000_000, Overdue(2_000_001)).Level.Should().Be(StatusRencanaLevel.Melenceng, "sisa just above 20%");
        Compute(0, 5_000_000, Overdue(1), Overdue(1, name: "B")).Level.Should().Be(StatusRencanaLevel.Waspada, "two small overdue rows");
        Compute(0, 5_000_000, Overdue(1), Overdue(1, name: "B"), Overdue(1, name: "C")).Level.Should().Be(StatusRencanaLevel.Melenceng);
    }

    [Fact]
    public void PartialOverdue_CountsOnlyRemainder()
    {
        var result = Compute(0, 5_000_000, Overdue(1_000_000, realisasi: 400_000));

        result.Terlambat.Should().ContainSingle().Which.Should().Match<OverdueItem>(o => o.Sisa == 600_000 && o.Status == RencanaStatus.Sebagian);
        result.TotalTerlambat.Should().Be(600_000);
    }

    [Fact]
    public void OverduePenalty_FromSangatOnTrack_StepsDownButNotBelowBase()
    {
        Compute(2_000_000, 5_000_000, Overdue(1), Overdue(1, name: "B"), Overdue(1, name: "C")).Level.Should().Be(StatusRencanaLevel.Waspada);
        Compute(2_000_000, 5_000_000, Overdue(1)).Level.Should().Be(StatusRencanaLevel.OnTrack);
    }
}
