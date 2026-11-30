using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Simulation;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class ScenarioCalculatorTests
{
    private static readonly SeedFixture Seed = SeedFixture.Default;
    private static readonly YearMonth Jan2027 = new(2027, 1);

    private static ScenarioInput Empty() => new(null, [], [], [], [], [], [], []);

    private static ScenarioLoan ScaledLoan(long pokok) => new(
        LoanTipe.Institusi, "Penawaran", new YearMonth(2026, 12), Pokok: pokok,
        Scale: new ScenarioScale(ExampleData.Loan1Pokok, ExampleData.Loan1Cair, ExampleData.Loan1Cicilan), TenorBulan: 12,
        BulanCicilanPertama: Jan2027);

    private static ScenarioResult Run(ScenarioInput input) =>
        ScenarioCalculator.Run(Seed.Input(CashflowMode.Proyeksi), Seed.LoansById, Seed.LoanItemsById, input, Seed.GajiDefault);

    [Theory]
    [MemberData(nameof(Table))]
    public void ScaleTable(long pokok)
    {
        var expected = ExampleData.ScenarioCase(pokok);
        var input = Empty() with
        {
            ExcludeLoanIds = [Seed.Loan1Id],
            IncludeLoanIds = expected.IncludeLoan2 ? [Seed.Loan2Id] : [],
            Loans = [ScaledLoan(pokok)],
        };

        var result = Run(input);

        result.Loans.Should().Equal(new ResolvedLoan("Penawaran", pokok, expected.Cair, expected.Cicilan));
        result.SaldoTerendah.Should().Be(new MonthSaldo(YearMonth.Parse(expected.LowestMonth), expected.LowestSaldo));
        result.TotalBiayaUtang.Should().Be(expected.TotalBiaya);
        result.Cicilan.Single().CicilanPerBulan.Should().Be(expected.Cicilan);
        result.SaldoAkhir.Saldo.Should().Be(expected.SaldoAkhir);
    }

    public static IEnumerable<object[]> Table() => ExampleData.ScenarioTheory();

    [Fact]
    public void ScaleTable_BelowBufferCase_IsFlaggedDiBawahBuffer()
    {
        var below = ExampleData.ScenarioCases().Single(c => c.BelowBuffer);

        var result = Run(Empty() with { ExcludeLoanIds = [Seed.Loan1Id], Loans = [ScaledLoan(below.Pokok)] });

        result.SaldoTerendah.Saldo.Should().BeLessThan(Seed.Buffer).And.BeGreaterThanOrEqualTo(0);
        result.Months.Single(m => m.Bulan == Jan2027).Status.Should().Be(MonthStatus.DiBawahBuffer);
    }

    [Fact]
    public void ScenarioLoan_ResultCarriesLinesAndPersenGaji()
    {
        var result = Run(Empty() with { ExcludeLoanIds = [Seed.Loan1Id], Loans = [ScaledLoan(ExampleData.Loan1Pokok)] });

        result.Cicilan.Single().PersenGaji.Should().BeApproximately(ExampleData.Loan1PersenGaji, 1e-9);
        result.BiayaPerPinjaman.Should().Equal(new LoanCost("Penawaran", ExampleData.Loan1Biaya));
        var jan = result.Months.Single(m => m.Bulan == Jan2027);
        jan.Lines.Should().Contain(l => l.Label == "Penawaran" && l.Nominal == ExampleData.Loan1Cicilan && l.Source == ScenarioLineSource.Scenario);
        jan.Lines.Should().NotContain(l => l.Label == Seed.Loan1.Nama);
        result.SaldoAkhir.Bulan.Should().Be(new YearMonth(2027, 12));
    }

    [Fact]
    public void MinimalPrincipal_MatchesExpected()
    {
        var input = Empty() with { ExcludeLoanIds = [Seed.Loan1Id], Loans = [ScaledLoan(1)] };

        var result = MinimalPrincipalSearch.Find(
            Seed.Input(CashflowMode.Proyeksi), Seed.LoansById, Seed.LoanItemsById, input, Seed.GajiDefault, 0, 500_000, 100_000_000);

        var expected = ExampleData.Expected.GetProperty("minimalPrincipal").GetProperty("found");
        result.Should().Be(new MinimalPrincipalResult(
            true,
            expected.GetProperty("pokok").GetInt64(),
            expected.GetProperty("cair").GetInt64(),
            expected.GetProperty("cicilan").GetInt64(),
            new MonthSaldo(Jan2027, expected.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64()),
            expected.GetProperty("checked").GetInt32()));
    }

    [Fact]
    public void MinimalPrincipal_NotReachable_ReturnsNotFound()
    {
        var input = Empty() with { ExcludeLoanIds = [Seed.Loan1Id], Loans = [ScaledLoan(1)] };

        var result = MinimalPrincipalSearch.Find(
            Seed.Input(CashflowMode.Proyeksi), Seed.LoansById, Seed.LoanItemsById, input, Seed.GajiDefault, 0, 500_000, 10_000_000);

        var expected = ExampleData.Expected.GetProperty("minimalPrincipal").GetProperty("notFound");
        result.Should().Be(new MinimalPrincipalResult(false, null, null, null, null, expected.GetProperty("checked").GetInt32()));
    }

    [Fact]
    public void MinimalPrincipal_LoanWithoutScale_Throws()
    {
        var input = Empty() with { Loans = [ScaledLoan(1) with { Scale = null, Cair = 1, Cicilan = 1 }] };

        var act = () => MinimalPrincipalSearch.Find(
            Seed.Input(CashflowMode.Proyeksi), Seed.LoansById, Seed.LoanItemsById, input, Seed.GajiDefault, 0, 500_000, 10_000_000);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MinimalPrincipal_TooManyCandidates_Throws()
    {
        var input = Empty() with { Loans = [ScaledLoan(1)] };

        var act = () => MinimalPrincipalSearch.Find(
            Seed.Input(CashflowMode.Proyeksi), Seed.LoansById, Seed.LoanItemsById, input, Seed.GajiDefault, 0, 1, 1_000_000_000_000);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void TanpaThr_Feb()
    {
        var result = Run(Empty() with { ExcludePlatformIds = [Seed.Id("THR")] });

        long Saldo(string bulan) => result.Months.Single(m => m.Bulan == YearMonth.Parse(bulan)).Saldo;
        var expected = ExampleData.Expected.GetProperty("tanpaThr");
        foreach (var pair in expected.GetProperty("saldo").EnumerateObject())
        {
            Saldo(pair.Name).Should().Be(pair.Value.GetInt64(), pair.Name);
        }

        result.BulanMinus.Should().Be(expected.GetProperty("bulanMinus").GetInt32());
        result.BulanDiBawahBuffer.Should().Be(expected.GetProperty("bulanDiBawahBuffer").GetInt32());
    }

    [Fact]
    public void Overrides_ReplaceCellValue_ExtraLinesAdd()
    {
        var input = Empty() with
        {
            Overrides = [new ScenarioOverride(Seed.Id("Kos"), Jan2027, 0)],
            ExtraIncome = [new ScenarioExtraLine("Bonus", Jan2027, 3_000_000)],
            ExtraExpense = [new ScenarioExtraLine("Servis", Jan2027, 1_000_000)],
        };

        var jan = Run(input).Months.Single(m => m.Bulan == Jan2027);

        jan.Masuk.Should().Be(ExampleData.Jan2027.Masuk + 3_000_000);
        jan.Keluar.Should().Be(ExampleData.Jan2027.Keluar - 1_450_000 + 1_000_000);
        jan.Lines.Should().Contain(l => l.Label == "Bonus" && l.Jenis == Jenis.PemasukanTambahan && l.Source == ScenarioLineSource.Scenario);
    }

    [Fact]
    public void ExcludeLoanNotInBaseline_Throws()
    {
        var act = () => Run(Empty() with { ExcludeLoanIds = [Seed.Loan2Id] });

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void DoesNotMutateBaseline()
    {
        var baseline = Seed.Input(CashflowMode.Proyeksi);
        var plans = baseline.Plans.ToList();
        var platforms = baseline.Platforms.ToList();

        ScenarioCalculator.Run(
            baseline,
            Seed.LoansById,
            Seed.LoanItemsById,
            Empty() with
            {
                ExcludeLoanIds = [Seed.Loan1Id],
                ExcludePlatformIds = [Seed.Id("THR")],
                ExtraIncome = [new ScenarioExtraLine("Bonus", Jan2027, 1)],
                Loans = [ScaledLoan(ExampleData.Loan1Pokok)],
            },
            Seed.GajiDefault);

        baseline.Plans.Should().Equal(plans);
        baseline.Platforms.Should().Equal(platforms);
    }
}
