using System.Diagnostics;

namespace Heico.Tests.Connection;

internal static class Wait
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // The listener and the connector work on background tasks, so the effect
    // of an action shows up a moment after the call that caused it. The
    // condition is polled instead of sleeping a fixed time: the test continues
    // as soon as it holds, and a failure names what was being waited for.
    public static async Task UntilAsync(Func<bool> condition, string expectation)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(watch.Elapsed < Timeout, $"Timed out waiting until {expectation}.");
            await Task.Delay(10);
        }
    }
}
