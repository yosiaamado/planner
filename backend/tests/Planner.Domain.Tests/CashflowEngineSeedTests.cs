using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class CashflowEngineSeedTests
{
    private static readonly SeedFixture Seed = SeedFixture.Default;

    private static CashflowResult Rencana() => CashflowEngine.Compute(Seed.Input());

    private static MonthResult Month(CashflowResult result, string bulan) =>
        result.Months.Single(m => m.Month == YearMonth.Parse(bulan));

    [Theory]
    [MemberData(nameof(Months))]
    public void RencanaMode_MatchesExpectedTable(string bulan)
    {
        var expected = ExampleData.Row(bulan);

        var row = Month(Rencana(), bulan);

        row.Masuk.Should().Be(expected.Masuk);
        row.Keluar.Should().Be(expected.Keluar);
        row.Sisa.Should().Be(expected.Sisa);
        row.Saldo.Should().Be(expected.Saldo);
        row.TabunganAmanKumulatif.Should().Be(expected.Aman);
        row.ExpectedTabungan.Should().Be(expected.Expected);
        row.TabunganSesuaiTarget.Should().Be(expected.SesuaiTarget);
        row.SisaCicilanKeDepan.Should().Be(expected.SisaCicilanKeDepan);
    }

    public static IEnumerable<object[]> Months() => ExampleData.RencanaTheory();

    [Fact]
    public void EndMonth_ClockDec2026_IsDec2027()
    {
        var result = Rencana();

        result.EndMonth.Should().Be(new YearMonth(2027, 12));
        result.Months.Should().HaveCount(ExampleData.Rencana.Count);
    }

    [Fact]
    public void Status_MatchesExpected_AndJan2027IsTheOnlyMinus()
    {
        var result = Rencana();

        Month(result, "2027-01").Status.Should().Be(MonthStatus.Minus);
        foreach (var expected in ExampleData.Rencana)
        {
            var status = Month(result, expected.Bulan).Status;
            SnakeCase.From(status.ToString()).Should().Be(expected.Status, expected.Bulan);
        }

        result.Months.Count(m => m.Status == MonthStatus.Minus).Should().Be(1);
    }

    [Fact]
    public void ExpectedAndTargetTabungan_CapAtTarget()
    {
        var result = Rencana();

        Month(result, "2027-02").ExpectedTabungan.Should().BeGreaterThan(ExampleData.Target);
        Month(result, "2027-02").TabunganSesuaiTarget.Should().Be(ExampleData.Target);
        Month(result, "2027-03").TabunganSesuaiTarget.Should().Be(Month(result, "2027-03").ExpectedTabungan);
        Month(result, "2026-12").ExpectedTabungan.Should().Be(0);
        Month(result, "2026-12").TabunganSesuaiTarget.Should().Be(0);
    }

    [Fact]
    public void SisaCicilanKeDepan_Dec2026_MatchesExpected_AndEndsAtZero()
    {
        var result = Rencana();

        Month(result, "2026-12").SisaCicilanKeDepan.Should().Be(ExampleData.Dashboard.GetProperty("sisaCicilanSetelahBulanIni").GetInt64());
        Month(result, "2027-12").SisaCicilanKeDepan.Should().Be(0);
    }

    [Fact]
    public void Loan2Active_TurnsMinusMonthPositive()
    {
        var result = CashflowEngine.Compute(Seed.Input(loan2Active: true));

        foreach (var pair in ExampleData.Expected.GetProperty("loan2Active").GetProperty("saldo").EnumerateObject())
        {
            Month(result, pair.Name).Saldo.Should().Be(pair.Value.GetInt64(), pair.Name);
        }

        Month(result, "2027-01").Saldo.Should().Be(ExampleData.Jan2027.Saldo + ExampleData.Loan2Cair);
        result.Months.Should().NotContain(m => m.Status == MonthStatus.Minus);
    }

    [Fact]
    public void ExtraInstalmentInMarch_ShiftsLaterSaldoOnly()
    {
        var extra = new PlatformRef(Guid.CreateVersion7(), "Cicilan tambahan", Jenis.CicilanUtang);
        var input = Seed.Input() with
        {
            Platforms = [.. Seed.Platforms, extra],
            Plans = [.. Seed.Input().Plans, new MonthAmount(extra.Id, new YearMonth(2027, 3), 500_000)],
        };

        var result = CashflowEngine.Compute(input);

        Month(result, "2027-03").Keluar.Should().Be(ExampleData.Row("2027-03").Keluar + 500_000);
        Month(result, "2027-03").Saldo.Should().Be(ExampleData.Row("2027-03").Saldo - 500_000);
        Month(result, "2027-12").Saldo.Should().Be(ExampleData.Row("2027-12").Saldo - 500_000);
        Month(result, "2027-02").Saldo.Should().Be(ExampleData.Feb2027.Saldo);
        Month(result, "2027-02").TabunganAmanKumulatif.Should().Be(ExampleData.Row("2027-04").Aman - 500_000);
    }

    [Fact]
    public void DuplicateAmounts_AreSummed()
    {
        var kos = Seed.Id("Kos");
        var input = Seed.Input() with
        {
            Plans = [.. Seed.Input().Plans, new MonthAmount(kos, Seed.StartMonth, 100_000)],
        };

        Month(CashflowEngine.Compute(input), "2026-12").Keluar.Should().Be(ExampleData.Dec2026.Keluar + 100_000);
    }

    [Fact]
    public void LastCicilanBeyondCurrentPlus12_ExtendsRange()
    {
        var extra = new PlatformRef(Guid.CreateVersion7(), "Cicilan panjang", Jenis.CicilanUtang);
        var input = Seed.Input() with
        {
            Platforms = [.. Seed.Platforms, extra],
            Plans = [.. Seed.Input().Plans, new MonthAmount(extra.Id, new YearMonth(2028, 6), 1_000)],
        };

        var result = CashflowEngine.Compute(input);

        result.EndMonth.Should().Be(new YearMonth(2028, 6));
        Month(result, "2027-12").SisaCicilanKeDepan.Should().Be(1_000);
    }

    [Fact]
    public void UnknownPlatformInPlans_Throws()
    {
        var input = Seed.Input() with
        {
            Plans = [new MonthAmount(Guid.NewGuid(), Seed.StartMonth, 1)],
        };

        var act = () => CashflowEngine.Compute(input);

        act.Should().Throw<ArgumentException>();
    }
}
