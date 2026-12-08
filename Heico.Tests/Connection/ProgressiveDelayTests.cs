using Heico.Core.Common;

namespace Heico.Tests.Connection;

public sealed class ProgressiveDelayTests
{
    [Fact]
    public void Delay_DoublesAfterEveryAttempt()
    {
        var delay = new ProgressiveDelay(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));

        Assert.Equal([1, 2, 4, 8, 16], NextSeconds(delay, 5));
    }

    [Fact]
    public void Delay_StopsGrowingAtTheMaximum()
    {
        var delay = new ProgressiveDelay(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));

        Assert.Equal([1, 2, 4, 8, 10, 10, 10], NextSeconds(delay, 7));
    }

    [Fact]
    public void Reset_StartsAgainFromTheMinimum()
    {
        var delay = new ProgressiveDelay(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        NextSeconds(delay, 4);

        delay.Reset();

        Assert.Equal([1, 2, 4], NextSeconds(delay, 3));
    }

    [Fact]
    public void EqualMinimumAndMaximum_GiveAConstantDelay()
    {
        var delay = new ProgressiveDelay(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3));

        Assert.Equal([3, 3, 3], NextSeconds(delay, 3));
    }

    [Fact]
    public void ZeroMinimum_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressiveDelay(TimeSpan.Zero, TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public void MaximumBelowMinimum_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressiveDelay(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1)));
    }

    private static double[] NextSeconds(ProgressiveDelay delay, int count)
    {
        var seconds = new double[count];
        for (var i = 0; i < count; i++)
            seconds[i] = delay.Next().TotalSeconds;

        return seconds;
    }
}
