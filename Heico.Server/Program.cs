using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Heico.Core.Logging;
using Heico.Server.Router;

namespace Heico.Server;

internal class Program
{
    private static readonly ManualResetEventSlim ShutdownEvent = new(false);

    private static void Main(string[] args)
    {
        var config = new ServerConfig("appsettings.json", CreateSelfSigned());
        Console.WriteLine($"Heico Server v{config.Version.Major}.{config.Version.Minor}.{config.Version.Revision}");
        Log.SetLevel(config.LogLevel);
        
        using (new AgentServer(config))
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

    private static X509Certificate2 CreateSelfSigned()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Heico", key, HashAlgorithmName.SHA256);

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddYears(10));

        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }
}