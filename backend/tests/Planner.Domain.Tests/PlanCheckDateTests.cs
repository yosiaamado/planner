using Planner.Domain.Common;
using Planner.Domain.Plans;

namespace Planner.Domain.Tests;

public class PlanCheckDateTests
{
    private static DateOnly For(string bulan, string today, Jenis jenis, int? due, int batas = 25) =>
        PlanCheckDate.For(YearMonth.Parse(bulan), DateOnly.Parse(today), jenis, due, batas);

    [Theory]
    [InlineData("2026-12", "2026-12-10", 5, "2026-12-10")]
    [InlineData("2026-12", "2026-12-10", null, "2026-12-10")]
    [InlineData("2027-02", "2027-03-10", 31, "2027-02-28")]
    [InlineData("2027-02", "2027-03-10", 15, "2027-02-15")]
    [InlineData("2027-02", "2027-03-10", null, "2027-02-28")]
    [InlineData("2028-02", "2028-03-10", null, "2028-02-29")]
    public void For_FollowsDueDayRule(string bulan, string today, int? due, string expected) =>
        For(bulan, today, Jenis.PengeluaranRutin, due).Should().Be(DateOnly.Parse(expected));

    [Fact]
    public void Pemasukan_UsesSettingsPaydayInPreviousMonth() =>
        For("2026-12", "2026-12-03", Jenis.Pemasukan, null, 25).Should().Be(new DateOnly(2026, 11, 25));

    [Fact]
    public void Pemasukan_PlatformDueDayWins() =>
        For("2026-12", "2026-12-03", Jenis.Pemasukan, 28, 25).Should().Be(new DateOnly(2026, 11, 28));

    [Fact]
    public void Pemasukan_ClampsToShortMonth() =>
        For("2027-03", "2027-03-10", Jenis.Pemasukan, null, 31).Should().Be(new DateOnly(2027, 2, 28));

    [Fact]
    public void PemasukanTambahanAndExpense_Unchanged()
    {
        For("2026-12", "2026-12-03", Jenis.PemasukanTambahan, 10).Should().Be(new DateOnly(2026, 12, 3));
        For("2026-11", "2026-12-03", Jenis.PemasukanTambahan, 10).Should().Be(new DateOnly(2026, 11, 10));
        For("2026-11", "2026-12-03", Jenis.PengeluaranRutin, 10).Should().Be(new DateOnly(2026, 11, 10));
    }
}
