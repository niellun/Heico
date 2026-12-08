using System.Reflection;
using Heico.Core.Logging;
using Heico.Server;
using Heico.Server.Router;
using Heico.Tests.Logging;

namespace Heico.Tests.Connection;

// What an operator sees in the log while a runner connects and leaves, at
// each log level.
[Collection(ConsoleCollection.Name)]
public sealed class ConnectionLogTests : IDisposable
{
    private readonly ConsoleCapture _console = new();
    private readonly ServerConfig _serverConfig = TestConfig.Server();
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(10));

    public void Dispose()
    {
        _timeout.Dispose();
        _console.Dispose();
    }

    [Fact]
    public async Task AtDebugLevel_EveryStepOnTheServerIsVisible()
    {
        var entries = await LogOfOneConnectionAsync(LogLevel.Debug);

        AssertInOrder(entries,
            "[AgentServer] Listening for agents on port",
            "[Connection] 0* [127.0.0.1]: accepted",
            $"[Connection] 0* [127.0.0.1]: v{_serverConfig.Protocol} log-test (test-box)",
            "[Connection] 0* [127.0.0.1]: TLS established",
            "[Connection] 0 [127.0.0.1]: accepted from pending 0",
            "[Connection] 0 [127.0.0.1]: connected",
            "[Connection] 0 [127.0.0.1]: connection closed gracefully",
            "[AgentServer] 0 [127.0.0.1]: active client removed",
            "[AgentServer] Stopped listening for agents");

        var init = entries.Single(entry => entry.Contains("0* [127.0.0.1]: v"));
        Assert.Contains($": v{_serverConfig.Protocol} log-test (test-box) v{AppVersion()} {_serverConfig.MachineId[..8]}", init);
    }

    [Fact]
    public async Task AtDebugLevel_TheClientLogsItsTls()
    {
        var entries = await LogOfOneConnectionAsync(LogLevel.Debug);

        Assert.Contains(entries, entry => entry.Contains("D [Connection] TLS established > Tls"));
    }

    [Fact]
    public async Task AtDebugLevel_HeartbeatsAreNotLogged()
    {
        var entries = await LogOfOneConnectionAsync(LogLevel.Debug);

        Assert.DoesNotContain(entries, entry => entry.Contains("eartbeat"));
    }

    [Fact]
    public async Task AtVerboseLevel_HeartbeatsAreVisibleOnBothSides()
    {
        var entries = await LogOfOneConnectionAsync(LogLevel.Verbose);

        Assert.Contains(entries, entry => entry.Contains("V [Connection] Heartbeat sent"));
        Assert.Contains(entries, entry => entry.Contains("V [Connection] 0 [127.0.0.1]: heartbeat"));
    }

    [Fact]
    public async Task AtInfoLevel_OnlyTheMainEventsAreLogged()
    {
        var entries = await LogOfOneConnectionAsync(LogLevel.Info);

        // No step-by-step detail, and nothing went wrong.
        Assert.All(entries, entry => Assert.Contains(" I [", entry));

        AssertInOrder(entries, "Listening for agents on port", ": connected", "connection closed gracefully", "Stopped listening for agents");
    }

    // Starts a server and a runner, waits long enough for a few heartbeats,
    // stops both and returns everything they logged.
    private async Task<string[]> LogOfOneConnectionAsync(LogLevel level)
    {
        Log.SetLevel(level);

        var listener = new AgentServer(_serverConfig);

        var clientConfig = TestConfig.Client(_serverConfig.ServerPort, heartbeatInterval: TimeSpan.FromMilliseconds(50));
        var runner = await TestRunner.ConnectAsync(clientConfig);
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the runner is connected");
        await Task.Delay(300);

        // The runner leaves first, so the server logs it as disconnected.
        runner.Dispose();
        await Wait.UntilAsync(() => listener.Runners.Count == 0, "the server notices that the runner left");
        listener.Dispose();

        return _console.StopLogAndReadEntries();
    }

    // The version the client reports: that of the program that runs, which
    // in a test is the test host.
    private static string AppVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version;
        return $"{version?.Major ?? 0}.{version?.Minor ?? 0}";
    }

    // Checks that the log has entries containing the given texts, one after
    // another. Other entries may lie between them: the server and the client
    // write to the same log here, so their lines are interleaved.
    private static void AssertInOrder(string[] entries, params string[] texts)
    {
        var position = 0;
        foreach (var text in texts)
        {
            var found = Array.FindIndex(entries, position, entry => entry.Contains(text));
            Assert.True(found >= 0, $"No \"{text}\" after line {position} of the log:\n{string.Join("\n", entries)}");
            position = found + 1;
        }
    }
}
