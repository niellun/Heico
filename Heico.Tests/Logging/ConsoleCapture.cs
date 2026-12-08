using Heico.Core.Logging;

namespace Heico.Tests.Logging;

// Redirects the console into memory for the duration of one test. Log writes
// straight to the console, so this is the only way to observe what it printed.
// Tests using it must belong to ConsoleCollection.
internal sealed class ConsoleCapture : IDisposable
{
    private readonly TextWriter _originalOut;
    private readonly StringWriter _output;

    public ConsoleCapture()
    {
        _originalOut = Console.Out;
        _output = new StringWriter();
        Console.SetOut(_output);
    }

    public void Dispose()
    {
        // The logger is static: stop it and restore the console so the next
        // test starts from the same state.
        Log.SetLevel(LogLevel.None);
        Console.SetOut(_originalOut);
    }

    // Log writes on a background thread, so its output is complete only after
    // it is stopped: stopping drains the queue and joins the thread. Returns
    // the log entries without the "Started" and "Stopped" announcements.
    public string[] StopLogAndReadEntries()
    {
        Log.SetLevel(LogLevel.None);
        return ReadLines()[1..^1];
    }

    public string[] ReadLines()
    {
        return _output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }
}
