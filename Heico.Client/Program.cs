using Heico.Client.Core;
using Heico.Core.Logging;

namespace Heico.Client;

internal class Program
{
    private static readonly ManualResetEventSlim ShutdownEvent = new(false);

    private static void Main(string[] args)
    {
        var config = new ClientConfig("appsettings.json");
        Console.WriteLine($"Heico Client v{config.Version.Major}.{config.Version.Minor}.{config.Version.Revision}");
        Log.SetLevel(config.LogLevel);

        using (new Agent(config))
        {
            Console.CancelKeyPress += OnCancelKeyPress;
            ShutdownEvent.Wait();
            Console.CancelKeyPress -= OnCancelKeyPress;
        }

        Log.Info("Shutdown");
    }

    private static void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        ShutdownEvent.Set();
    }
}
