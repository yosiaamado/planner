using Planner.Domain.Common;
using Planner.Domain.LivingCost;

namespace Planner.Domain.Tests;

public class PaydayPeriodTests
{
    [Fact]
    public void For_Dec_Batas25()
    {
        PaydayPeriod.For(YearMonth.Parse("2026-12"), 25).Should().Be((new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 24)));
        PaydayPeriod.MonthOf(new DateOnly(2026, 12, 26), 25).Should().Be(YearMonth.Parse("2027-01"));
        PaydayPeriod.MonthOf(new DateOnly(2026, 12, 3), 25).Should().Be(YearMonth.Parse("2026-12"));
        PaydayPeriod.MonthOf(new DateOnly(2026, 12, 25), 25).Should().Be(YearMonth.Parse("2027-01"));
        PaydayPeriod.For(YearMonth.Parse("2027-03"), 31).Should().Be((new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 30)));
    }

    [Theory]
    [InlineData("2027-03", 29, "2027-02-28", "2027-03-28")]
    [InlineData("2028-03", 30, "2028-02-29", "2028-03-29")]
    [InlineData("2027-01", 31, "2026-12-31", "2027-01-30")]
    [InlineData("2027-02", 31, "2027-01-31", "2027-02-27")]
    public void For_ClampsDayToShortMonth_AndPeriodsAreContiguous(string bulan, int batas, string mulai, string selesai)
    {
        var month = YearMonth.Parse(bulan);

        PaydayPeriod.For(month, batas).Should().Be((DateOnly.Parse(mulai), DateOnly.Parse(selesai)));
        PaydayPeriod.For(month.AddMonths(1), batas).Mulai.Should().Be(DateOnly.Parse(selesai).AddDays(1));
    }

    [Theory]
    [InlineData("2027-02-27", 31, "2027-02")]
    [InlineData("2027-02-28", 31, "2027-03")]
    [InlineData("2028-02-28", 30, "2028-02")]
    [InlineData("2028-02-29", 30, "2028-03")]
    [InlineData("2026-12-31", 31, "2027-01")]
    [InlineData("2027-01-30", 31, "2027-01")]
    public void MonthOf_AroundShortMonthAndYearBoundary(string date, int batas, string expected) =>
        PaydayPeriod.MonthOf(DateOnly.Parse(date), batas).Should().Be(YearMonth.Parse(expected));
}
