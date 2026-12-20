using System.Text;
using Dabu.Core.Security;

namespace Dabu.Tests;

public sealed class TotpTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    public void CodesMatchTheRfc6238TestVectors(long unixSeconds, string expected)
    {
        var step = Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(unixSeconds));

        Assert.Equal(expected, Totp.CodeAt(RfcSecret, step));
    }

    [Theory]
    [InlineData(-30, true)]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(-60, false)]
    [InlineData(60, false)]
    public void ACodeIsAcceptedOneStepEitherSideOfNow(int offsetSeconds, bool accepted)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_766_000_010);
        var code = Totp.CodeAt(RfcSecret, Totp.StepAt(now.AddSeconds(offsetSeconds)));

        Assert.Equal(accepted, Totp.MatchingStep(RfcSecret, code, now) is not null);
    }

    [Fact]
    public void SpacesInATypedCodeAreIgnored()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_766_000_010);
        var code = Totp.CodeAt(RfcSecret, Totp.StepAt(now));

        Assert.NotNull(Totp.MatchingStep(RfcSecret, $"{code[..3]} {code[3..]}", now));
    }

    [Theory]
    [InlineData("foobar", "MZXW6YTBOI")]
    [InlineData("f", "MY")]
    [InlineData("", "")]
    public void SecretsAreWrittenInBase32(string input, string expected)
    {
        Assert.Equal(expected, Totp.ToBase32(Encoding.ASCII.GetBytes(input)));
    }

    [Fact]
    public void RecoveryCodesAreUniqueAndMatchHoweverTheyAreTyped()
    {
        var codes = RecoveryCodes.Generate();

        Assert.Equal(RecoveryCodes.Count, codes.Distinct().Count());
        Assert.Equal(RecoveryCodes.Hash(codes[0]), RecoveryCodes.Hash(codes[0].ToUpperInvariant().Replace("-", " ")));
    }
}
