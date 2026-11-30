using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Loans;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class LoanPlanGeneratorTests
{
    private static readonly SeedFixture Seed = SeedFixture.Default;

    [Fact]
    public void Loan1_Generates13Items()
    {
        var items = LoanPlanGenerator.Generate(Seed.Loan1);

        items.Should().HaveCount(13);
        items[0].Should().Be(new MonthAmount(Seed.Id("Pinjaman cair"), new YearMonth(2026, 12), ExampleData.Loan1Cair));
        var cicilan = items.Skip(1).ToList();
        cicilan.Should().OnlyContain(i => i.PlatformId == Seed.Id("Pinjaman Bank H") && i.Nominal == ExampleData.Loan1Cicilan);
        cicilan.Select(i => i.Month).Should().Equal(Enumerable.Range(0, 12).Select(i => new YearMonth(2027, 1).AddMonths(i)));
    }

    [Fact]
    public void Loan2_Generates2Items()
    {
        var items = LoanPlanGenerator.Generate(Seed.Loan2);

        items.Should().Equal(
            new MonthAmount(Seed.Id("Pinjam ke teman"), new YearMonth(2026, 12), ExampleData.Loan2Cair),
            new MonthAmount(Seed.Id("Bayar ke teman"), new YearMonth(2027, 2), ExampleData.Loan2TotalKembali));
    }

    [Fact]
    public void Institusi_MissingTenor_Throws()
    {
        var act = () => LoanPlanGenerator.Generate(Seed.Loan1 with { TenorBulan = null });

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Institusi_ZeroTenor_Throws()
    {
        var act = () => LoanPlanGenerator.Generate(Seed.Loan1 with { TenorBulan = 0 });

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Pribadi_EmptySchedule_Throws()
    {
        var act = () => LoanPlanGenerator.Generate(Seed.Loan2 with { JadwalKembali = [] });

        act.Should().Throw<ArgumentException>();
    }
}
