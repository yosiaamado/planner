using Planner.Domain.JoinPlans;

namespace Planner.Domain.Tests;

public class JoinCodeTests
{
    [Fact]
    public void Alphabet_HasNoAmbiguousCharacters()
    {
        JoinCode.Alphabet.Length.Should().Be(31);
        JoinCode.Alphabet.IndexOfAny(['0', 'O', '1', 'I', 'L']).Should().Be(-1);
    }

    [Fact]
    public void Generate_ProducesWellFormedCodes()
    {
        for (var i = 0; i < 10_000; i++)
        {
            var code = JoinCode.Generate();
            code.Length.Should().Be(6);
            JoinCode.IsWellFormed(code).Should().BeTrue();
        }
    }

    [Fact]
    public void Normalize_TrimsAndUppercases() => JoinCode.Normalize(" k7mpq2 ").Should().Be("K7MPQ2");

    [Theory]
    [InlineData("K7MPQ0")]
    [InlineData("K7MPQ")]
    [InlineData("K7MPQ22")]
    [InlineData("k7mpq2")]
    public void IsWellFormed_RejectsBadCodes(string code) => JoinCode.IsWellFormed(code).Should().BeFalse();

    [Fact]
    public void IsWellFormed_AcceptsValidCode() => JoinCode.IsWellFormed("K7MPQ2").Should().BeTrue();
}
