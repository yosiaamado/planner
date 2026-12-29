using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Domain.Tests;

public class BalanceAdjustmentEngineTests
{
    private static readonly Guid Gaji = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Kos = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly YearMonth Oct = new(2026, 10);
    private static readonly YearMonth Nov = new(2026, 11);
    private static readonly YearMonth Dec = new(2026, 12);
    private static readonly YearMonth Jan = new(2027, 1);

    private static CashflowInput Input(CashflowMode mode, IReadOnlyList<BalanceAdjustmentAmount>? adjustments, YearMonth? start = null)
    {
        var months = new[] { Oct, Nov, Dec, Jan };
        return new CashflowInput(
            start ?? Oct,
            Nov,
            null,
            10_000_000,
            500_000,
            1_000_000,
            mode,
            [new PlatformRef(Gaji, "Gaji", Jenis.Pemasukan), new PlatformRef(Kos, "Kos", Jenis.PengeluaranRutin)],
            months.SelectMany(m => new[] { new MonthAmount(Gaji, m, 8_000_000), new MonthAmount(Kos, m, 3_000_000) }).ToList(),
            new[] { Oct, Nov }.SelectMany(m => new[] { new MonthAmount(Gaji, m, 7_500_000), new MonthAmount(Kos, m, 2_800_000) }).ToList(),
            new HashSet<(Guid, YearMonth)>(),
            adjustments);
    }

    private static readonly BalanceAdjustmentAmount[] Shift = [new(Nov, -250_000)];

    private static void AssertShifted(CashflowResult baseline, CashflowResult shifted, long shift, YearMonth from)
    {
        shifted.Months.Should().HaveSameCount(baseline.Months);
        for (var i = 0; i < baseline.Months.Count; i++)
        {
            var b = baseline.Months[i];
            var s = shifted.Months[i];
            s.Month.Should().Be(b.Month);
            s.Masuk.Should().Be(b.Masuk);
            s.Keluar.Should().Be(b.Keluar);
            if (b.Month < from)
            {
                s.Saldo.Should().Be(b.Saldo);
                s.Sisa.Should().Be(b.Sisa);
                s.Penyesuaian.Should().Be(0);
            }
            else
            {
                s.Saldo.Should().Be(b.Saldo + shift);
                s.Sisa.Should().Be(b.Sisa + (b.Month == from ? shift : 0));
                s.Penyesuaian.Should().Be(b.Month == from ? shift : 0);
            }

            s.Sisa.Should().Be(s.Masuk - s.Keluar + s.Penyesuaian);
        }
    }

    [Fact]
    public void AnchorPlan_PlanFollowsProjectedBalanceFromTheAdjustedMonth()
    {
        var input = Input(CashflowMode.Rencana, Shift);
        var plain = CashflowEngine.Compute(input).Months;
        var anchored = CashflowEngine.Compute(CashflowEngine.AnchorPlan(input)).Months;
        var projected = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, Shift)).Months;

        // Oct: income 500.000 short, its open 200.000 bill still counted (-500.000). Nov: plan still expected in full, adjustment -250.000.
        anchored.Single(m => m.Month == Oct).Should().BeEquivalentTo(plain.Single(m => m.Month == Oct), o => o
            .Excluding(m => m.TabunganAmanKumulatif).Excluding(m => m.ExpectedTabungan).Excluding(m => m.TabunganSesuaiTarget));
        anchored.Single(m => m.Month == Nov).Penyesuaian.Should().Be(-750_000);
        for (var i = 1; i < anchored.Count; i++)
        {
            anchored[i].Saldo.Should().Be(projected[i].Saldo);
            anchored[i].Status.Should().Be(projected[i].Status);
            anchored[i].Sisa.Should().Be(plain[i].Sisa);
            anchored[i].TotalAset.Should().Be(projected[i].TotalAset);
        }
    }

    [Fact]
    public void AnchorPlan_WithoutAdjustmentsLeavesThePlanAlone()
    {
        var input = Input(CashflowMode.Rencana, null);
        CashflowEngine.AnchorPlan(input).Should().BeSameAs(input);
    }

    [Fact]
    public void Realisasi_AdjustmentShiftsSisaAndSaldoFromItsMonth()
    {
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Realisasi, null));
        var shifted = CashflowEngine.Compute(Input(CashflowMode.Realisasi, Shift));

        AssertShifted(baseline, shifted, -250_000, Nov);
        shifted.Months.Single(m => m.Month == Oct).Saldo.Should().Be(baseline.Months.Single(m => m.Month == Oct).Saldo);
        shifted.Months.Single(m => m.Month == Nov).Penyesuaian.Should().Be(-250_000);
    }

    [Fact]
    public void Proyeksi_ShiftsEveryLaterMonthByExactlySelisih()
    {
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, null));
        var shifted = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, Shift));

        AssertShifted(baseline, shifted, -250_000, Nov);
        shifted.Months.Where(m => m.Month > Nov).Should().NotBeEmpty().And.OnlyContain(m => m.Penyesuaian == 0);
    }

    [Fact]
    public void Proyeksi_SumsSeveralAdjustmentsInSameMonth()
    {
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, null));
        var shifted = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, [new(Nov, -250_000), new(Nov, 100_000)]));

        AssertShifted(baseline, shifted, -150_000, Nov);
    }

    [Fact]
    public void Rencana_IgnoresAdjustments()
    {
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Rencana, null));
        var shifted = CashflowEngine.Compute(Input(CashflowMode.Rencana, Shift));

        shifted.Months.Should().HaveSameCount(baseline.Months);
        for (var i = 0; i < baseline.Months.Count; i++)
        {
            shifted.Months[i].Saldo.Should().Be(baseline.Months[i].Saldo);
            shifted.Months[i].Sisa.Should().Be(baseline.Months[i].Sisa);
            shifted.Months[i].Penyesuaian.Should().Be(0);
        }
    }

    [Fact]
    public void AdjustmentBeforeStartMonth_IsIgnored()
    {
        var baseline = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, null));
        var shifted = CashflowEngine.Compute(Input(CashflowMode.Proyeksi, [new(new YearMonth(2026, 9), -250_000)]));

        for (var i = 0; i < baseline.Months.Count; i++)
        {
            shifted.Months[i].Saldo.Should().Be(baseline.Months[i].Saldo);
            shifted.Months[i].Sisa.Should().Be(baseline.Months[i].Sisa);
            shifted.Months[i].Penyesuaian.Should().Be(0);
        }
    }
}
