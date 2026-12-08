using System.Collections.Concurrent;
using System.Diagnostics;

namespace Heico.Core.Logging;

public sealed class Log : IDisposable
{
    private static Log? _instance;
    private static volatile LogLevel _level = LogLevel.None;
    private static readonly Lock Lock = new();

    private readonly BlockingCollection<LogEntry> _queue;
    private readonly Thread _thread;

    private Log()
    {
        _queue = new BlockingCollection<LogEntry>();
        _thread = new Thread(ProcessQueue)
        {
            IsBackground = true,
            Name = "Log"
        };
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} Started");
        _thread.Start();
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join();
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} Stopped");
    }

    public static void SetLevel(LogLevel level)
    {
        lock (Lock)
        {
            if (_level == level)
                return;
            _level = level;

            if (_level == LogLevel.None)
            {
                if (_instance == null)
                    return;
                _instance.Dispose();
                _instance = null;
            }
            else
            {
                if (_instance != null)
                    return;
                _instance = new Log();
                AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            }
        }
    }

    public static void Error(string message)
    {
        if (LogLevel.Error > _level)
            return;
        Enqueue(LogLevel.Error, message);
    }

    public static void Error(string format, params object?[] args)
    {
        if (LogLevel.Error > _level)
            return;
        Enqueue(LogLevel.Error, string.Format(format, args));
    }

    public static void Warn(string message)
    {
        if (LogLevel.Warning > _level)
            return;
        Enqueue(LogLevel.Warning, message);
    }

    public static void Warn(string format, params object?[] args)
    {
        if (LogLevel.Warning > _level)
            return;
        Enqueue(LogLevel.Warning, string.Format(format, args));
    }

    public static void Info(string message)
    {
        if (LogLevel.Info > _level)
            return;
        Enqueue(LogLevel.Info, message);
    }

    public static void Info(string format, params object?[] args)
    {
        if (LogLevel.Info > _level)
            return;
        Enqueue(LogLevel.Info, string.Format(format, args));
    }

    public static void Debug(string message)
    {
        if (LogLevel.Debug > _level)
            return;
        Enqueue(LogLevel.Debug, message);
    }

    public static void Debug(string format, params object?[] args)
    {
        if (LogLevel.Debug > _level)
            return;
        Enqueue(LogLevel.Debug, string.Format(format, args));
    }

    public static void Verbose(string message)
    {
        if (LogLevel.Verbose > _level)
            return;
        Enqueue(LogLevel.Verbose, message);
    }

    public static void Verbose(string format, params object?[] args)
    {
        if (LogLevel.Verbose > _level)
            return;
        Enqueue(LogLevel.Verbose, string.Format(format, args));
    }

    private static void Enqueue(LogLevel level, string message)
    {
        var instance = _instance;
        if (instance == null)
            return;

        var type = new StackTrace().GetFrame(2)?.GetMethod()?.DeclaringType;

        // Async methods and lambdas are compiled into nested classes with generated
        // names such as "<RunAsync>d__5"; step out to the class that was written.
        while (type?.DeclaringType != null && type.Name.StartsWith('<'))
            type = type.DeclaringType;

        instance._queue.Add(new LogEntry(DateTime.Now, level, type?.Name ?? "Unknown", message));
    }

    private static void OnProcessExit(object? sender, EventArgs e)
    {
        lock (Lock)
        {
            if (_instance == null)
                return;
            _instance.Dispose();
            _instance = null;
        }
    }

    private void ProcessQueue()
    {
        var originalColor = Console.ForegroundColor;
        foreach (var entry in _queue.GetConsumingEnumerable())
        {
            var color = GetColor(entry.Level);

            Console.ForegroundColor = color;
            Console.Write($"{entry.Time:HH:mm:ss} {entry.Level.ToString()[..1]}");

            Console.ForegroundColor = originalColor;
            Console.Write(" [");

            Console.ForegroundColor = color;
            Console.Write(entry.Caller);

            Console.ForegroundColor = originalColor;
            Console.WriteLine($"] {entry.Message}");
        }

        Console.ForegroundColor = originalColor;
    }

    private static ConsoleColor GetColor(LogLevel level)
    {
        switch (level)
        {
            case LogLevel.Error:
                return ConsoleColor.Red;
            case LogLevel.Warning:
                return ConsoleColor.Yellow;
            case LogLevel.Info:
                return ConsoleColor.Cyan;
            case LogLevel.Debug:
                return ConsoleColor.Green;
            case LogLevel.Verbose:
                return ConsoleColor.Gray;
            default:
                return ConsoleColor.White;
        }
    }
}