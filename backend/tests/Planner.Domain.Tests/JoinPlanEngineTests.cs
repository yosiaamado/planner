using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

public class JoinPlanEngineTests
{
    private static readonly YearMonth Nov = new(2026, 11);
    private static readonly YearMonth Dec = new(2026, 12);
    private static readonly CashflowMode[] Modes = [CashflowMode.Rencana, CashflowMode.Realisasi, CashflowMode.Proyeksi];

    private static CashflowInput Empty(CashflowMode mode, YearMonth start, YearMonth current) =>
        new(start, current, null, 10_000_000, 0, 0, mode, [], [], [], new HashSet<(Guid, YearMonth)>());

    private static MonthResult At(CashflowResult result, YearMonth month) => result.Months.Single(m => m.Month == month);

    [Fact]
    public void NoJoinPlan_ResultsIdenticalToBaseline()
    {
        var seed = SeedFixture.Default;
        foreach (var mode in Modes)
        {
            var plain = CashflowEngine.Compute(seed.Input(mode));
            var explicitEmpty = CashflowEngine.Compute(seed.Input(mode) with { JoinPlanAwal = 0, JoinPlanActuals = [] });

            explicitEmpty.Should().BeEquivalentTo(plain);
            foreach (var month in plain.Months)
            {
                month.JoinPlan.Should().Be(0);
                month.MutasiJoinPlan.Should().Be(0);
                month.TotalAset.Should().Be(month.Saldo + month.Tabungan);
            }
        }
    }

    [Fact]
    public void Deposit_MovesMoneyFromSaldoToJoinPlan()
    {
        foreach (var mode in Modes)
        {
            var input = Empty(mode, Dec, Dec) with { JoinPlanActuals = [new JoinPlanActualAmount(Dec, 1_500_000, 0)] };

            var dec = At(CashflowEngine.Compute(input), Dec);

            dec.Saldo.Should().Be(8_500_000);
            dec.JoinPlan.Should().Be(1_500_000);
            dec.MutasiJoinPlan.Should().Be(1_500_000);
            dec.TotalAset.Should().Be(10_000_000);
            dec.Sisa.Should().Be(0);
        }
    }

    [Fact]
    public void ReturnTarik_RestoresSaldo()
    {
        foreach (var mode in Modes)
        {
            var baseline = At(CashflowEngine.Compute(Empty(mode, Nov, Dec)), Dec);
            var input = Empty(mode, Nov, Dec) with
            {
                JoinPlanActuals = [new JoinPlanActualAmount(Nov, 2_000_000, 0), new JoinPlanActualAmount(Dec, 0, 2_000_000)],
            };

            var result = CashflowEngine.Compute(input);

            At(result, Nov).JoinPlan.Should().Be(2_000_000);
            At(result, Dec).JoinPlan.Should().Be(0);
            At(result, Dec).Saldo.Should().Be(baseline.Saldo);
        }
    }

    [Fact]
    public void WithSavings_TotalAsetInvariant()
    {
        foreach (var mode in Modes)
        {
            var input = Empty(mode, Nov, Dec) with
            {
                SaldoAwalTabungan = 700_000,
                SavingsActuals = [new SavingsActualAmount(Nov, 300_000, 0), new SavingsActualAmount(Dec, 0, 100_000)],
                JoinPlanAwal = 400_000,
                JoinPlanActuals = [new JoinPlanActualAmount(Nov, 1_000_000, 0), new JoinPlanActualAmount(Dec, 200_000, 600_000)],
            };
            var withoutAssets = CashflowEngine.Compute(Empty(mode, Nov, Dec));

            var result = CashflowEngine.Compute(input);

            foreach (var month in result.Months)
            {
                month.TotalAset.Should().Be(At(withoutAssets, month.Month).Saldo + 700_000 + 400_000);
            }
        }
    }
}
