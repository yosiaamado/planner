using Planner.Domain.Common;

namespace Planner.Domain.Tests;

public class YearMonthTests
{
    [Fact]
    public void Parse_RoundTripsToString() => YearMonth.Parse("2027-01").ToString().Should().Be("2027-01");

    [Theory]
    [InlineData("2027-13")]
    [InlineData("2027-00")]
    [InlineData("2027-1")]
    [InlineData("27-01")]
    [InlineData("2027/01")]
    [InlineData("")]
    public void TryParse_Invalid_ReturnsFalse(string text) => YearMonth.TryParse(text, out _).Should().BeFalse();

    [Fact]
    public void AddMonths_CrossesYearBoundaryBothWays()
    {
        YearMonth.Parse("2026-12").AddMonths(1).Should().Be(new YearMonth(2027, 1));
        YearMonth.Parse("2027-01").AddMonths(-1).Should().Be(new YearMonth(2026, 12));
        YearMonth.Parse("2026-12").AddMonths(25).Should().Be(new YearMonth(2029, 1));
    }

    [Fact]
    public void MonthsUntil_And_Comparison_AreConsistent()
    {
        var dec = new YearMonth(2026, 12);
        var jan = new YearMonth(2027, 1);
        dec.MonthsUntil(jan).Should().Be(1);
        jan.MonthsUntil(dec).Should().Be(-1);
        (dec < jan).Should().BeTrue();
        (jan >= dec).Should().BeTrue();
        (jan <= jan.AddMonths(0)).Should().BeTrue();
        dec.CompareTo(dec).Should().Be(0);
    }

    [Fact]
    public void From_And_FirstDay() => YearMonth.From(new DateOnly(2026, 12, 28)).FirstDay.Should().Be(new DateOnly(2026, 12, 1));

    [Fact]
    public void JenisHelpers_ClassifyIncomeAndBill()
    {
        Jenis.PemasukanTambahan.IsIncome().Should().BeTrue();
        Jenis.CicilanUtang.IsBill().Should().BeTrue();
        Jenis.Pemasukan.IsBill().Should().BeFalse();
    }
}
