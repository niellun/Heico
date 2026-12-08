using Heico.Core.Logging;

namespace Heico.Tests.Logging;

[Collection(ConsoleCollection.Name)]
public sealed class LogTests : IDisposable
{
    private const string TimePattern = @"\d{2}:\d{2}:\d{2}";

    private readonly ConsoleCapture _console = new();

    public void Dispose()
    {
        _console.Dispose();
    }

    [Fact]
    public void Info_WritesTimeLevelCallerAndMessage()
    {
        Log.SetLevel(LogLevel.Info);

        Log.Info("Hello");

        var entries = _console.StopLogAndReadEntries();
        var entry = Assert.Single(entries);
        Assert.Matches($"^{TimePattern} I \\[LogTests\\] Hello$", entry);
    }

    [Fact]
    public async Task Caller_InAsyncMethod_IsTheClassThatLogged()
    {
        Log.SetLevel(LogLevel.Info);

        // After the await the method continues inside a compiler-generated class.
        await Task.Yield();
        Log.Info("Hello");

        var entries = _console.StopLogAndReadEntries();
        var entry = Assert.Single(entries);
        Assert.Contains(" [LogTests] ", entry);
    }

    [Fact]
    public void Caller_InLambda_IsTheClassThatLogged()
    {
        Log.SetLevel(LogLevel.Info);

        Action log = () => Log.Info("Hello");
        log();

        var entries = _console.StopLogAndReadEntries();
        var entry = Assert.Single(entries);
        Assert.Contains(" [LogTests] ", entry);
    }

    [Fact]
    public void FormatOverload_InsertsArguments()
    {
        Log.SetLevel(LogLevel.Info);

        Log.Info("Value {0} and {1}", 42, "text");

        var entries = _console.StopLogAndReadEntries();
        var entry = Assert.Single(entries);
        Assert.EndsWith("] Value 42 and text", entry);
    }

    [Fact]
    public void EveryLevel_IsWrittenWithItsLetter()
    {
        Log.SetLevel(LogLevel.Verbose);

        Log.Error("message");
        Log.Warn("message");
        Log.Info("message");
        Log.Debug("message");
        Log.Verbose("message");

        var entries = _console.StopLogAndReadEntries();
        Assert.Equal(["E", "W", "I", "D", "V"], entries.Select(LevelLetter));
    }

    [Fact]
    public void LevelsAboveConfigured_AreNotWritten()
    {
        Log.SetLevel(LogLevel.Warning);

        Log.Error("message");
        Log.Warn("message");
        Log.Info("message");
        Log.Debug("message");
        Log.Verbose("message");

        var entries = _console.StopLogAndReadEntries();
        Assert.Equal(["E", "W"], entries.Select(LevelLetter));
    }

    [Fact]
    public void Entries_AreWrittenInTheOrderTheyWereLogged()
    {
        Log.SetLevel(LogLevel.Info);

        // Enough entries to queue up behind the writer thread.
        var count = 500;
        for (var i = 0; i < count; i++)
            Log.Info("entry {0}", i);

        var entries = _console.StopLogAndReadEntries();
        Assert.Equal(count, entries.Length);
        for (var i = 0; i < count; i++)
            Assert.EndsWith($"] entry {i}", entries[i]);
    }

    [Fact]
    public void StartAndStop_AreAnnounced()
    {
        Log.SetLevel(LogLevel.Info);
        Log.SetLevel(LogLevel.None);

        var lines = _console.ReadLines();
        Assert.Equal(2, lines.Length);
        Assert.Matches($"^{TimePattern} Started$", lines[0]);
        Assert.Matches($"^{TimePattern} Stopped$", lines[1]);
    }

    [Fact]
    public void AfterStop_NothingIsWritten()
    {
        Log.SetLevel(LogLevel.Info);
        Log.SetLevel(LogLevel.None);
        var linesAfterStop = _console.ReadLines().Length;

        Log.Error("ignored");

        Assert.Equal(linesAfterStop, _console.ReadLines().Length);
    }

    // An entry looks like "12:34:56 I [Caller] message": the letter follows the time.
    private static string LevelLetter(string entry)
    {
        return entry.Split(' ')[1];
    }
}
