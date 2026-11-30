using Planner.Domain.Bills;

namespace Planner.Domain.Tests;

public class BillStatusCalculatorTests
{
    [Fact]
    public void PartialThenLunas()
    {
        BillStatusCalculator.Evaluate(2_450_000, 1_500_000, false)
            .Should().Be(new BillEvaluation(BillStatus.Sebagian, 950_000, 0));
        BillStatusCalculator.Evaluate(2_450_000, 2_450_000, false)
            .Should().Be(new BillEvaluation(BillStatus.Lunas, 0, 0));
    }

    [Fact]
    public void BelumBayar_SisaIsPlan()
    {
        BillStatusCalculator.Evaluate(2_450_000, 0, false)
            .Should().Be(new BillEvaluation(BillStatus.BelumBayar, 2_450_000, 0));
    }

    [Fact]
    public void LebihBayar_ReportsOverpayment()
    {
        BillStatusCalculator.Evaluate(2_450_000, 3_500_000, false)
            .Should().Be(new BillEvaluation(BillStatus.LebihBayar, 0, 1_050_000));
    }

    [Fact]
    public void TanpaRencana_WhenOnlyActual()
    {
        BillStatusCalculator.Evaluate(0, 50_000, false)
            .Should().Be(new BillEvaluation(BillStatus.TanpaRencana, 0, 0));
    }

    [Fact]
    public void ManualLunas_OverridesPartialPayment()
    {
        BillStatusCalculator.Evaluate(2_450_000, 1_500_000, true)
            .Should().Be(new BillEvaluation(BillStatus.Lunas, 0, 0));
        BillStatusCalculator.Evaluate(2_450_000, 3_500_000, true)
            .Should().Be(new BillEvaluation(BillStatus.Lunas, 0, 1_050_000));
    }

    [Fact]
    public void NoBill_ReturnsNull()
    {
        BillStatusCalculator.Evaluate(0, 0, false).Should().BeNull();
        BillStatusCalculator.Evaluate(0, 0, true).Should().BeNull();
    }

    [Fact]
    public void NegativeAmounts_Throw()
    {
        var act = () => BillStatusCalculator.Evaluate(-1, 0, false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MonthIsLunas_OnlyWhenNoOpenBills()
    {
        var lunas = new BillEvaluation(BillStatus.Lunas, 0, 0);
        var lebih = new BillEvaluation(BillStatus.LebihBayar, 0, 10);
        var tanpaRencana = new BillEvaluation(BillStatus.TanpaRencana, 0, 0);

        BillStatusCalculator.MonthIsLunas([lunas, lebih, tanpaRencana]).Should().BeTrue();
        BillStatusCalculator.MonthIsLunas([lunas, new BillEvaluation(BillStatus.Sebagian, 5, 0)]).Should().BeFalse();
        BillStatusCalculator.MonthIsLunas([lunas, new BillEvaluation(BillStatus.BelumBayar, 5, 0)]).Should().BeFalse();
        BillStatusCalculator.MonthIsLunas([]).Should().BeTrue();
    }
}
