using Planner.Domain.Plans;

namespace Planner.Domain.Tests;

public class RencanaStatusCalculatorTests
{
    [Theory]
    [InlineData(1000, 0, false, RencanaStatus.Belum, 1000, 0)]
    [InlineData(1000, 400, false, RencanaStatus.Sebagian, 600, 0)]
    [InlineData(1000, 1000, false, RencanaStatus.Lunas, 0, 0)]
    [InlineData(1000, 1300, false, RencanaStatus.Lebih, 0, 300)]
    [InlineData(1000, 0, true, RencanaStatus.Lunas, 0, 0)]
    [InlineData(0, 500, false, RencanaStatus.TanpaRencana, 0, 0)]
    public void Evaluate_Matrix(long rencana, long realisasi, bool manual, RencanaStatus status, long sisa, long lebih) =>
        RencanaStatusCalculator.Evaluate(rencana, realisasi, manual).Should().Be(new RencanaEvaluation(status, sisa, lebih));

    [Fact]
    public void Evaluate_NoPlanNoRealisasi_ReturnsNull() =>
        RencanaStatusCalculator.Evaluate(0, 0, false).Should().BeNull();

    [Fact]
    public void Evaluate_ManualWithOverpayment_StaysLunasAndReportsLebih() =>
        RencanaStatusCalculator.Evaluate(1000, 1300, true).Should().Be(new RencanaEvaluation(RencanaStatus.Lunas, 0, 300));
}
