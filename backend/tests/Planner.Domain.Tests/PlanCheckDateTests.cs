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
    [InlineData("2027-01", "2026-12-28", 5, "2026-12-28")]
    public void For_FollowsDueDayRule(string bulan, string today, int? due, string expected) =>
        For(bulan, today, Jenis.PengeluaranRutin, due).Should().Be(DateOnly.Parse(expected));

    [Theory]
    [InlineData("2027-01", "2026-12-24", Jenis.CicilanUtang, 5, 25, true)]
    [InlineData("2027-01", "2026-12-25", Jenis.CicilanUtang, 5, 25, true)]
    [InlineData("2027-01", "2026-12-25", Jenis.PengeluaranRutin, 28, 25, true)]
    [InlineData("2027-01", "2026-12-25", Jenis.Pemasukan, 28, 25, false)]
    [InlineData("2027-01", "2026-12-28", Jenis.Pemasukan, 28, 25, true)]
    [InlineData("2027-01", "2026-12-27", Jenis.Pemasukan, null, 28, false)]
    [InlineData("2027-01", "2026-12-01", Jenis.CicilanUtang, 5, 28, true)]
    [InlineData("2027-01", "2026-12-28", Jenis.PengeluaranRutin, null, 28, true)]
    [InlineData("2027-02", "2026-12-31", Jenis.CicilanUtang, 5, 25, true)]
    [InlineData("2027-11", "2026-12-01", Jenis.PengeluaranRutin, null, 25, true)]
    [InlineData("2027-02", "2026-12-31", Jenis.Pemasukan, null, 25, false)]
    [InlineData("2027-01", "2026-12-24", Jenis.PemasukanTambahan, null, 25, false)]
    [InlineData("2027-01", "2026-12-25", Jenis.PemasukanTambahan, null, 25, true)]
    [InlineData("2027-03", "2027-02-28", Jenis.Pemasukan, null, 31, true)]
    [InlineData("2026-12", "2026-12-01", Jenis.CicilanUtang, 5, 25, true)]
    public void IsCheckWindowOpen_ExpensesAnyMonth_IncomeFromPayday(string bulan, string today, Jenis jenis, int? due, int batas, bool open) =>
        PlanCheckDate.IsCheckWindowOpen(YearMonth.Parse(bulan), DateOnly.Parse(today), jenis, due, batas).Should().Be(open);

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
