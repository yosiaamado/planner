using System.Text.Json;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Loans;
using Planner.Domain.Simulation;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

// Opt-in local check of the owner's real budget. seed/seed.json and seed/expected.local.json are gitignored,
// so on CI and fresh clones every test here is skipped.
public class RealSeedAcceptanceTests
{
    private static readonly YearMonth Jan2027 = new(2027, 1);

    private static (SeedFixture Seed, JsonElement Expected) Fixture()
    {
        string seedPath;
        string expectedPath;
        try
        {
            seedPath = ExampleData.FindUp(Path.Combine("seed", "seed.json"));
            expectedPath = ExampleData.FindUp(Path.Combine("seed", "expected.local.json"));
        }
        catch (FileNotFoundException)
        {
            Assert.Skip("seed/seed.json atau seed/expected.local.json tidak ada (file lokal, tidak di-commit).");
            throw;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(expectedPath));
        return (SeedFixture.Load(seedPath), doc.RootElement.Clone());
    }

    private static MonthResult Month(CashflowResult result, string bulan) => result.Months.Single(m => m.Month == YearMonth.Parse(bulan));

    private static ScenarioInput Empty() => new(null, [], [], [], [], [], [], []);

    private static ScenarioLoan Scaled(SeedFixture seed, long pokok) => new(
        LoanTipe.Institusi, "Penawaran", seed.Loan1.BulanCair, Pokok: pokok,
        Scale: new ScenarioScale(seed.Loan1.Pokok!.Value, seed.Loan1.Cair, seed.Loan1.Cicilan!.Value),
        TenorBulan: seed.Loan1.TenorBulan, BulanCicilanPertama: seed.Loan1.BulanCicilanPertama);

    private static ScenarioResult Run(SeedFixture seed, ScenarioInput input) =>
        ScenarioCalculator.Run(seed.Input(CashflowMode.Proyeksi), seed.LoansById, seed.LoanItemsById, input, seed.GajiDefault);

    [Fact]
    public void Rencana_MatchesLocalExpectedTable()
    {
        var (seed, expected) = Fixture();

        var result = CashflowEngine.Compute(seed.Input());

        var rows = expected.GetProperty("rencana").EnumerateArray().ToList();
        result.Months.Should().HaveCount(rows.Count);
        foreach (var row in rows)
        {
            var month = Month(result, row.GetProperty("bulan").GetString()!);
            month.Masuk.Should().Be(row.GetProperty("masuk").GetInt64());
            month.Keluar.Should().Be(row.GetProperty("keluar").GetInt64());
            month.Sisa.Should().Be(row.GetProperty("sisa").GetInt64());
            month.Saldo.Should().Be(row.GetProperty("saldo").GetInt64());
            month.TabunganAmanKumulatif.Should().Be(row.GetProperty("aman").GetInt64());
        }

        foreach (var pair in expected.GetProperty("sisaCicilanKeDepan").EnumerateObject())
        {
            Month(result, pair.Name).SisaCicilanKeDepan.Should().Be(pair.Value.GetInt64(), pair.Name);
        }
    }

    [Fact]
    public void Loan2Active_MatchesLocalExpected()
    {
        var (seed, expected) = Fixture();

        var result = CashflowEngine.Compute(seed.Input(loan2Active: true));

        foreach (var pair in expected.GetProperty("loan2Active").EnumerateObject())
        {
            Month(result, pair.Name).Saldo.Should().Be(pair.Value.GetInt64(), pair.Name);
        }

        result.Months.Should().NotContain(m => m.Status == MonthStatus.Minus);
    }

    [Fact]
    public void Loan1Math_MatchesLocalExpected()
    {
        var (seed, expected) = Fixture();
        var loan = expected.GetProperty("loan1");

        var costs = LoanMath.Costs(seed.Loan1);
        var monthly = LoanMath.MonthlyIrr(seed.Loan1.Cair, seed.Loan1.Cicilan!.Value, seed.Loan1.TenorBulan!.Value);

        costs.Should().Be(new LoanCosts(
            loan.GetProperty("totalDibayar").GetInt64(), loan.GetProperty("biaya").GetInt64(), loan.GetProperty("potongan").GetInt64()));
        monthly.Should().BeApproximately(loan.GetProperty("irrBulanan").GetDouble(), 1e-6);
        LoanMath.AnnualFromMonthly(monthly!.Value).Should().BeApproximately(loan.GetProperty("irrTahunan").GetDouble(), 1e-6);
        LoanMath.Schedule(seed.Loan1)[0].SisaUtangSetelah.Should().Be(loan.GetProperty("sisaSetelahCicilanPertama").GetInt64());
    }

    [Fact]
    public void ScaleTable_MatchesLocalExpected()
    {
        var (seed, expected) = Fixture();

        foreach (var row in expected.GetProperty("scenarioTable").EnumerateArray())
        {
            var pokok = row.GetProperty("pokok").GetInt64();
            var include = row.GetProperty("includeLoan2").GetBoolean();

            var result = Run(seed, Empty() with
            {
                ExcludeLoanIds = [seed.Loan1Id],
                IncludeLoanIds = include ? [seed.Loan2Id] : [],
                Loans = [Scaled(seed, pokok)],
            });

            result.Loans.Should().Equal(new ResolvedLoan("Penawaran", pokok, row.GetProperty("cair").GetInt64(), row.GetProperty("cicilan").GetInt64()));
            result.SaldoTerendah.Should().Be(new MonthSaldo(Jan2027, row.GetProperty("saldoTerendah").GetInt64()));
            result.TotalBiayaUtang.Should().Be(row.GetProperty("totalBiaya").GetInt64());
        }
    }

    [Fact]
    public void MinimalPrincipal_MatchesLocalExpected()
    {
        var (seed, expected) = Fixture();
        var want = expected.GetProperty("minimalPrincipal");

        var result = MinimalPrincipalSearch.Find(
            seed.Input(CashflowMode.Proyeksi), seed.LoansById, seed.LoanItemsById,
            Empty() with { ExcludeLoanIds = [seed.Loan1Id], Loans = [Scaled(seed, 1)] },
            seed.GajiDefault, 0, want.GetProperty("step").GetInt64(), 100_000_000);

        result.Should().Be(new MinimalPrincipalResult(
            true, want.GetProperty("pokok").GetInt64(), want.GetProperty("cair").GetInt64(), want.GetProperty("cicilan").GetInt64(),
            new MonthSaldo(Jan2027, want.GetProperty("saldoTerendah").GetInt64()), want.GetProperty("checked").GetInt32()));
    }

    [Fact]
    public void TanpaThr_MatchesLocalExpected()
    {
        var (seed, expected) = Fixture();
        var want = expected.GetProperty("tanpaThr");

        var result = Run(seed, Empty() with { ExcludePlatformIds = [seed.Id("THR")] });

        foreach (var pair in want.GetProperty("saldo").EnumerateObject())
        {
            result.Months.Single(m => m.Bulan == YearMonth.Parse(pair.Name)).Saldo.Should().Be(pair.Value.GetInt64(), pair.Name);
        }

        result.BulanMinus.Should().Be(want.GetProperty("bulanMinus").GetInt32());
        result.BulanDiBawahBuffer.Should().Be(want.GetProperty("bulanDiBawahBuffer").GetInt32());
    }
}
