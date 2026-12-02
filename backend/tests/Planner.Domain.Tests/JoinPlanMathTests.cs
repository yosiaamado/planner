using Planner.Domain.Entities;
using Planner.Domain.JoinPlans;

namespace Planner.Domain.Tests;

public class JoinPlanMathTests
{
    [Theory]
    [InlineData(3_500_000, 5_000_000, 70)]
    [InlineData(1_500_000, 5_000_000, 30)]
    [InlineData(4_999_999, 5_000_000, 99)]
    [InlineData(6_000_000, 5_000_000, 120)]
    [InlineData(0, 5_000_000, 0)]
    [InlineData(-10, 5_000_000, 0)]
    public void Persen_FloorsAndMayExceed100(long total, long target, int expected) =>
        JoinPlanMath.Persen(total, target).Should().Be(expected);

    [Fact]
    public void Tercapai_TrueAtTarget()
    {
        JoinPlanMath.Tercapai(5_000_000, 5_000_000).Should().BeTrue();
        JoinPlanMath.Tercapai(4_999_999, 5_000_000).Should().BeFalse();
    }

    [Fact]
    public void RunningBalance_NegativeWhenSetorMissing()
    {
        JoinPlanMath.RunningBalanceStaysNonNegative([(SavingsTipe.Setor, 1000), (SavingsTipe.Tarik, 1000)]).Should().BeTrue();
        JoinPlanMath.RunningBalanceStaysNonNegative([(SavingsTipe.Tarik, 1000)]).Should().BeFalse();
    }
}
