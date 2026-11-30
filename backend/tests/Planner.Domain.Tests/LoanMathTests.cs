using Planner.Domain.Common;
using Planner.Domain.Loans;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class LoanMathTests
{
    private static readonly SeedFixture Seed = SeedFixture.Default;

    [Fact]
    public void Loan1Costs()
    {
        LoanMath.Costs(Seed.Loan1).Should().Be(new LoanCosts(ExampleData.Loan1TotalDibayar, ExampleData.Loan1Biaya, ExampleData.Loan1Potongan));
    }

    [Fact]
    public void Loan2Cost()
    {
        LoanMath.Costs(Seed.Loan2).Should().Be(new LoanCosts(ExampleData.Loan2TotalKembali, ExampleData.Loan2Biaya, null));
    }

    [Fact]
    public void Loan1Irr()
    {
        var monthly = LoanMath.MonthlyIrr(ExampleData.Loan1Cair, ExampleData.Loan1Cicilan, ExampleData.Loan1Tenor);

        monthly.Should().BeApproximately(ExampleData.Loan1IrrMonthly, 1e-6);
        LoanMath.AnnualFromMonthly(monthly!.Value).Should().BeApproximately(ExampleData.Loan1IrrAnnual, 1e-6);
    }

    [Fact]
    public void Irr_NoCost_IsZero()
    {
        LoanMath.MonthlyIrr(12_000_000, 1_000_000, 12).Should().Be(0);
    }

    [Fact]
    public void Irr_InvalidTenor_IsNull()
    {
        LoanMath.MonthlyIrr(12_000_000, 1_000_000, 0).Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(ScaleCases))]
    public void Scale_Rounding(long pokok, long cair, long cicilan)
    {
        LoanMath.Scale(pokok, ExampleData.Loan1Pokok, ExampleData.Loan1Cair).Should().Be(cair);
        LoanMath.Scale(pokok, ExampleData.Loan1Pokok, ExampleData.Loan1Cicilan).Should().Be(cicilan);
    }

    public static IEnumerable<object[]> ScaleCases() => ExampleData.Expected.GetProperty("scale").EnumerateArray()
        .Select(s => new object[] { s.GetProperty("pokok").GetInt64(), s.GetProperty("cair").GetInt64(), s.GetProperty("cicilan").GetInt64() });

    [Theory]
    [InlineData(1, 2, 3, 2)]
    [InlineData(1, 3, 1, 0)]
    [InlineData(5, 10, 3, 2)]
    public void Scale_HalfRoundsAwayFromZero(long pokok, long refPokok, long reference, long expected)
    {
        LoanMath.Scale(pokok, refPokok, reference).Should().Be(expected);
    }

    [Fact]
    public void Scale_ZeroReference_Throws()
    {
        var act = () => LoanMath.Scale(1, 0, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void BreakEven()
    {
        var be = ExampleData.Expected.GetProperty("breakEven");
        var a = be.GetProperty("a");
        var equal = be.GetProperty("equal");
        var higher = be.GetProperty("bHigherInstalment");
        long cairA = a.GetProperty("cair").GetInt64(), cicA = a.GetProperty("cicilan").GetInt64();
        var tenor = equal.GetProperty("tenor").GetInt32();

        var result = LoanMath.BreakEven(cairA, cicA, equal.GetProperty("cair").GetInt64(), equal.GetProperty("cicilan").GetInt64(), tenor);

        result.Should().Be(new BreakEvenResult(
            equal.GetProperty("breakEvenMonths").GetDouble(), equal.GetProperty("costA").GetInt64(), equal.GetProperty("costB").GetInt64(), CheaperLoan.Sama));
        LoanMath.BreakEven(cairA, cicA, equal.GetProperty("cair").GetInt64(), cicA, tenor).BreakEvenMonths.Should().BeNull();
        LoanMath.BreakEven(cairA, cicA, higher.GetProperty("cair").GetInt64(), higher.GetProperty("cicilan").GetInt64(), tenor).Cheaper
            .Should().Be(higher.GetProperty("cheaper").GetString() == "a" ? CheaperLoan.A : CheaperLoan.B);
    }

    [Fact]
    public void Schedule_Loan1_SisaUtangSetelah()
    {
        var schedule = LoanMath.Schedule(Seed.Loan1);

        schedule.Should().HaveCount(ExampleData.Loan1Tenor);
        schedule[0].Should().Be(new LoanScheduleRow(new YearMonth(2027, 1), ExampleData.Loan1Cicilan, ExampleData.Loan1SisaSetelahPertama));
        schedule[^1].SisaUtangSetelah.Should().Be(0);
    }
}
