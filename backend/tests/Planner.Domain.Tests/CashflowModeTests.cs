using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class CashflowModeTests
{
    private static readonly SeedFixture Seed = SeedFixture.Default;
    private static readonly YearMonth Dec = new(2026, 12);

    private static MonthResult Month(CashflowResult result, YearMonth bulan) => result.Months.Single(m => m.Month == bulan);

    [Theory]
    [InlineData(1_500_000, 0)]
    [InlineData(3_500_000, 1_050_000)]
    public void Proyeksi_CurrentMonth_MaxOfActualAndPlan(long actual, long extraOverPlan)
    {
        var input = Seed.Input(CashflowMode.Proyeksi, actuals: [new MonthAmount(Seed.Id("Paylater A"), Dec, actual)]);

        Month(CashflowEngine.Compute(input), Dec).Keluar.Should().Be(ExampleData.Dec2026.Keluar + extraOverPlan);
    }

    [Fact]
    public void Proyeksi_ManualLunas_UsesActual()
    {
        var paylater = Seed.Id("Paylater A");
        var input = Seed.Input(
            CashflowMode.Proyeksi,
            actuals: [new MonthAmount(paylater, Dec, 1_500_000)],
            paid: [(paylater, Dec)]);

        var dec = Month(CashflowEngine.Compute(input), Dec);

        dec.Keluar.Should().Be(ExampleData.Dec2026.Keluar - 2_450_000 + 1_500_000);
        dec.Saldo.Should().Be(ExampleData.Dec2026.Saldo + 2_450_000 - 1_500_000);
    }

    [Fact]
    public void Proyeksi_PreviousMonth_KeepsUnpaidBillsButNotMissingIncomeOrDailyBudget()
    {
        var kos = Seed.Id("Kos");
        var input = Seed.Input(CashflowMode.Proyeksi, current: new YearMonth(2027, 1));
        var planned = input.Plans.Where(p => p.Month == Dec && p.PlatformId == kos).Sum(p => p.Nominal);

        var open = Month(CashflowEngine.Compute(input), Dec);
        var paid = Month(CashflowEngine.Compute(input with { PaidAdjustments = new HashSet<(Guid, YearMonth)> { (kos, Dec) } }), Dec);
        var daily = Month(CashflowEngine.Compute(input with { DailyExpenseId = kos }), Dec);

        planned.Should().BePositive();
        open.Masuk.Should().Be(0);
        open.Keluar.Should().Be(ExampleData.Dec2026.Keluar);
        paid.Keluar.Should().Be(ExampleData.Dec2026.Keluar - planned);
        daily.Keluar.Should().Be(ExampleData.Dec2026.Keluar - planned);
    }

    [Fact]
    public void Proyeksi_OlderMonth_UsesActualOnly()
    {
        var input = Seed.Input(
            CashflowMode.Proyeksi,
            current: new YearMonth(2027, 2),
            actuals: [new MonthAmount(Seed.Id("Kos"), Dec, 2_000_000)]);

        var dec = Month(CashflowEngine.Compute(input), Dec);

        dec.Masuk.Should().Be(0);
        dec.Keluar.Should().Be(2_000_000);
        dec.Saldo.Should().Be(ExampleData.SaldoAwal - 2_000_000);
    }

    [Fact]
    public void Proyeksi_FutureMonth_UsesPlanIgnoringActual()
    {
        var input = Seed.Input(
            CashflowMode.Proyeksi,
            actuals: [new MonthAmount(Seed.Id("Kos"), new YearMonth(2027, 3), 9_000_000)]);

        Month(CashflowEngine.Compute(input), new YearMonth(2027, 3)).Keluar.Should().Be(ExampleData.Row("2027-03").Keluar);
    }

    [Fact]
    public void Proyeksi_NoTransactions_EqualsRencana()
    {
        var proyeksi = CashflowEngine.Compute(Seed.Input(CashflowMode.Proyeksi));
        var rencana = CashflowEngine.Compute(Seed.Input());

        proyeksi.Months.Select(m => (m.Month, m.Saldo)).Should().Equal(rencana.Months.Select(m => (m.Month, m.Saldo)));
    }

    [Fact]
    public void Realisasi_NoTransactions_SaldoEqualsSaldoAwal()
    {
        var result = CashflowEngine.Compute(Seed.Input(CashflowMode.Realisasi));

        result.Months.Should().OnlyContain(m => m.Saldo == ExampleData.SaldoAwal);
    }

    [Fact]
    public void Realisasi_UsesActualsOnly()
    {
        var input = Seed.Input(CashflowMode.Realisasi, actuals: [new MonthAmount(Seed.Id("Kos"), Dec, 2_000_000)]);

        var dec = Month(CashflowEngine.Compute(input), Dec);

        dec.Keluar.Should().Be(2_000_000);
        dec.Saldo.Should().Be(ExampleData.SaldoAwal - 2_000_000);
    }

    [Fact]
    public void ArchivedPlatformStillCounted()
    {
        // The engine has no notion of "archived": every platform in the input is calculated.
        var result = CashflowEngine.Compute(Seed.Input());

        Month(result, Dec).Keluar.Should().Be(ExampleData.Dec2026.Keluar);
        Month(result, Dec).ByPlatform.Should().ContainKey(Seed.Id("Kartu Kredit B"));
    }

    [Fact]
    public void MonthsBeyondMaxRange_Throws()
    {
        var input = Seed.Input() with { RequestedEnd = new YearMonth(9000, 1) };

        var act = () => CashflowEngine.Compute(input);

        act.Should().Throw<CashflowRangeException>();
    }

    [Fact]
    public void LastCicilanBeyondMaxRange_IsClamped_NotThrown()
    {
        var late = new PlatformRef(Guid.CreateVersion7(), "Terlalu jauh", Jenis.CicilanUtang);
        var input = Seed.Input() with
        {
            Platforms = [.. Seed.Platforms, late],
            Plans = [.. Seed.Input().Plans, new MonthAmount(late.Id, new YearMonth(2207, 1), 1_000)],
        };

        var result = CashflowEngine.Compute(input);

        result.Months.Should().HaveCount(CashflowEngine.MaxMonths);
        result.EndMonth.Should().Be(Seed.StartMonth.AddMonths(CashflowEngine.MaxMonths - 1));
        result.Months[0].SisaCicilanKeDepan.Should().Be(ExampleData.Dec2026.SisaCicilanKeDepan + 1_000);
    }

    [Fact]
    public void RequestedEndBeforeDefault_DoesNotShrinkRange()
    {
        var input = Seed.Input() with { RequestedEnd = new YearMonth(2027, 2) };

        CashflowEngine.Compute(input).EndMonth.Should().Be(new YearMonth(2027, 12));
    }
}
