using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class SavingsEngineTests
{
    private static readonly Guid Gaji = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Kos = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly YearMonth Oct = new(2026, 10);
    private static readonly YearMonth Nov = new(2026, 11);
    private static readonly YearMonth Dec = new(2026, 12);
    private static readonly YearMonth Jan = new(2027, 1);

    private static readonly CashflowMode[] Modes = [CashflowMode.Rencana, CashflowMode.Realisasi, CashflowMode.Proyeksi];

    private static CashflowInput Input(
        CashflowMode mode,
        YearMonth current,
        long saldoAwalTabungan = 0,
        IReadOnlyList<SavingsPlanAmount>? plans = null,
        IReadOnlyList<SavingsActualAmount>? actuals = null,
        IReadOnlySet<YearMonth>? paid = null)
    {
        var months = new[] { Oct, Nov, Dec, Jan };
        return new CashflowInput(
            Oct,
            current,
            null,
            10_000_000,
            500_000,
            1_000_000,
            mode,
            [new PlatformRef(Gaji, "Gaji", Jenis.Pemasukan), new PlatformRef(Kos, "Kos", Jenis.PengeluaranRutin)],
            months.SelectMany(m => new[] { new MonthAmount(Gaji, m, 5_000_000), new MonthAmount(Kos, m, 3_000_000) }).ToList(),
            new[] { Oct, Nov, Dec }.SelectMany(m => new[] { new MonthAmount(Gaji, m, 5_000_000), new MonthAmount(Kos, m, 3_000_000) }).ToList(),
            new HashSet<(Guid, YearMonth)>(),
            null,
            saldoAwalTabungan,
            plans,
            actuals,
            paid);
    }

    private static MonthResult At(CashflowResult result, YearMonth month) => result.Months.Single(m => m.Month == month);

    [Fact]
    public void NoSavings_ResultsIdenticalToBaseline()
    {
        var seed = SeedFixture.Default;
        foreach (var mode in Modes)
        {
            var plain = CashflowEngine.Compute(seed.Input(mode));
            var explicitEmpty = CashflowEngine.Compute(seed.Input(mode) with
            {
                SaldoAwalTabungan = 0,
                SavingsPlans = [],
                SavingsActuals = [],
                SavingsPaid = new HashSet<YearMonth>(),
            });

            explicitEmpty.Should().BeEquivalentTo(plain);
            var running = seed.SaldoAwal;
            foreach (var month in plain.Months)
            {
                running += month.Sisa;
                month.Saldo.Should().Be(running);
                month.MutasiTabungan.Should().Be(0);
                month.Tabungan.Should().Be(0);
                month.TotalAset.Should().Be(month.Saldo);
            }
        }

        var rencana = CashflowEngine.Compute(seed.Input()).Months.ToDictionary(m => m.Month.ToString());
        foreach (var expected in ExampleData.Rencana)
        {
            rencana[expected.Bulan].Saldo.Should().Be(expected.Saldo);
            rencana[expected.Bulan].TabunganAmanKumulatif.Should().Be(expected.Aman);
        }
    }

    [Fact]
    public void Rencana_PlannedDeposit_ReducesSaldo()
    {
        var input = Input(CashflowMode.Rencana, Dec, plans: [new SavingsPlanAmount(Dec, 1_000_000)]) with
        {
            StartMonth = Dec,
            Plans = [new MonthAmount(Gaji, Dec, 5_000_000), new MonthAmount(Kos, Dec, 3_000_000)],
        };

        var december = At(CashflowEngine.Compute(input), Dec);

        december.Saldo.Should().Be(11_000_000);
        december.MutasiTabungan.Should().Be(1_000_000);
        december.Tabungan.Should().Be(1_000_000);
        december.TotalAset.Should().Be(12_000_000);
        december.Sisa.Should().Be(2_000_000);
    }

    [Fact]
    public void Realisasi_Withdrawal_IncreasesSaldo()
    {
        var actuals = new[] { new SavingsActualAmount(Nov, 2_000_000, 0), new SavingsActualAmount(Dec, 0, 500_000) };
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Realisasi, Dec));

        var result = CashflowEngine.Compute(Input(CashflowMode.Realisasi, Dec, saldoAwalTabungan: 1_000_000, actuals: actuals));

        At(result, Nov).Tabungan.Should().Be(3_000_000);
        At(result, Dec).Tabungan.Should().Be(2_500_000);
        At(result, Dec).Saldo.Should().Be(At(baseline, Dec).Saldo - 1_500_000);
    }

    [Fact]
    public void Proyeksi_CurrentMonth_Rule()
    {
        var plans = new[] { new SavingsPlanAmount(Nov, 1_000_000), new SavingsPlanAmount(Dec, 1_000_000), new SavingsPlanAmount(Jan, 700_000) };
        var actuals = new[] { new SavingsActualAmount(Oct, 200_000, 0), new SavingsActualAmount(Dec, 400_000, 100_000) };

        var open = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, Dec, plans: plans, actuals: actuals));
        var paid = CashflowEngine.Compute(
            Input(CashflowMode.Proyeksi, Dec, plans: plans, actuals: actuals, paid: new HashSet<YearMonth> { Dec }));

        At(open, Dec).MutasiTabungan.Should().Be(900_000);
        At(paid, Dec).MutasiTabungan.Should().Be(300_000);
        At(open, Oct).MutasiTabungan.Should().Be(200_000);
        At(open, Nov).MutasiTabungan.Should().Be(0);
        At(open, Jan).MutasiTabungan.Should().Be(700_000);
    }

    [Fact]
    public void TotalAsetInvariant_AllModes()
    {
        var plans = new[] { new SavingsPlanAmount(Oct, 500_000), new SavingsPlanAmount(Dec, 1_000_000), new SavingsPlanAmount(Jan, 250_000) };
        var actuals = new[]
        {
            new SavingsActualAmount(Oct, 600_000, 0),
            new SavingsActualAmount(Nov, 100_000, 300_000),
            new SavingsActualAmount(Dec, 400_000, 100_000),
        };
        foreach (var mode in Modes)
        {
            var baseline = CashflowEngine.Compute(Input(mode, Dec));
            var withSavings = CashflowEngine.Compute(
                Input(mode, Dec, saldoAwalTabungan: 750_000, plans: plans, actuals: actuals, paid: new HashSet<YearMonth> { Dec }));

            withSavings.Months.Should().HaveSameCount(baseline.Months);
            for (var i = 0; i < baseline.Months.Count; i++)
            {
                (withSavings.Months[i].TotalAset - baseline.Months[i].Saldo).Should().Be(750_000, $"{mode} {baseline.Months[i].Month}");
                withSavings.Months[i].Sisa.Should().Be(baseline.Months[i].Sisa);
            }
        }
    }
}
