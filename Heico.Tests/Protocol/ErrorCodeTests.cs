using Heico.Core.Protocol;

namespace Heico.Tests.Protocol;

public sealed class ErrorCodeTests
{
    [Fact]
    public void EveryCode_HasItsOwnDescription()
    {
        var descriptions = Enum.GetValues<ErrorCode>().Select(code => code.GetDescription()).ToArray();

        Assert.Equal(descriptions.Length, descriptions.Distinct().Count());
    }

    [Fact]
    public void CodesSent_AreGroupedLikeHttpStatusCodes()
    {
        // 4xx: the client did something wrong. 5xx: the server cannot take it now.
        var sent = Enum.GetValues<ErrorCode>().Where(code => code != ErrorCode.Unknown);

        Assert.All(sent, code => Assert.InRange((int)code, 400, 599));
    }

    [Fact]
    public void Unknown_IsMinusOne()
    {
        Assert.Equal(-1, (int)ErrorCode.Unknown);
        Assert.Equal("Unknown error", ErrorCode.Unknown.GetDescription());
    }

    [Fact]
    public void ValueWithoutAName_IsDescribedAsUnknown()
    {
        Assert.Equal("Unknown error", ((ErrorCode)999).GetDescription());
    }
}
