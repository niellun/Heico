namespace Heico.Core.Logging;

internal struct LogEntry
{
    internal readonly DateTime Time;
    internal readonly LogLevel Level;
    internal readonly string Caller;
    internal readonly string Message;

    internal LogEntry(DateTime time, LogLevel level, string caller, string message)
    {
        Time = time;
        Level = level;
        Caller = caller;
        Message = message;
    }
}