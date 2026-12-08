using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Heico.Core.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Win32;

namespace Heico.Core;

public abstract class Configuration
{
    private const ushort ProtocolVersion = 1;  
    
    private const string AuthPrefix = "HeicoClientAuthCode";

    private const string HandshakePrefix = "HeicoTlsCode";
    
    protected Configuration(string configFile)
    {
        _configFile = configFile;
        _settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(_configFile, true, false)
            .Build();
      
        var secret = _settings["Server:Secret"] ?? string.Empty;
        if (secret.Length < 16)
            Log.Warn("Shared secret is {0} characters long, which may be insecure", secret.Length);        

        var version = Assembly.GetEntryAssembly()?.GetName().Version;          

        Version = version ?? new Version(0, 0);
        LogLevel = Get("LogLevel", LogLevel.Info);
        MachineId = GetSystemId();
        ServerAddress = GetServerAddress("Server:Address");
        ServerPort = GetServerPort("Server:Port", 9093);
        AuthorisationCode = SHA256.HashData(Encoding.UTF8.GetBytes(AuthPrefix + secret));
        TlsCode = SHA256.HashData(Encoding.UTF8.GetBytes(HandshakePrefix + secret));
    }      

    public Version Version { get; }
    
    public LogLevel LogLevel { get; }

    public ushort Protocol => ProtocolVersion;

    public string MachineId { get; }
    
    public IPAddress ServerAddress { get; }
    
    public int ServerPort { get; }    
    
    public byte[] AuthorisationCode { get; }

    public byte[] TlsCode { get; }

    public string Get(string key, string defaultValue)
    {
        var value = _settings[key];
        return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
    }

    public LogLevel Get(string key, LogLevel defaultValue)
    {
        return Enum.TryParse(_settings[key], true, out LogLevel value)
            ? value
            : defaultValue;
    }

    public int Get(string key, int defaultValue)
    {
        return int.TryParse(_settings[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : defaultValue;
    }
    
    public TimeSpan Get(string key, TimeSpan defaultValue)
    {
        return TimeSpan.TryParse(_settings[key], CultureInfo.InvariantCulture, out var value)
            ? value
            : defaultValue;
    }
    
    private IPAddress GetServerAddress(string path)
    {
        var ip = _settings[path];
        if (string.IsNullOrWhiteSpace(ip))
            return IPAddress.Any;

        if (IPAddress.TryParse(ip.Trim(), out var address)) 
            return address;
        
        Log.Warn("Can't parse \"{0}\" as valid IP address", ip);
        return IPAddress.Any;
    }
    
    private int GetServerPort(string path, int defaultValue)
    {
        var port = Get(path, defaultValue);
        if (port >= IPEndPoint.MinPort && port <= IPEndPoint.MaxPort) 
            return port;
        Log.Warn("Server port {0} is out of range, using default {1}", port, defaultValue);
        return defaultValue;
    }

    private static string GetSystemId()
    {
        var result = "";

        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                result = key?.GetValue("MachineGuid") as string ?? string.Empty;
            }

            if (OperatingSystem.IsMacOS())
            {
                var start = new ProcessStartInfo("ioreg", "-rd1 -c IOPlatformExpertDevice")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                };

                using var process = Process.Start(start);
                if (process != null)
                {
                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    foreach (var line in output.Split('\n'))
                    {
                        var parts = line.Split('"');
                        if (line.Contains("\"IOPlatformUUID\"") && parts.Length >= 4)
                        {
                            result = parts[3];
                            break;
                        }
                    }
                }
            }

            if (OperatingSystem.IsLinux())
            {
                if (File.Exists("/etc/machine-id"))
                {
                    result = File.ReadAllText("/etc/machine-id");
                }
                else if (File.Exists("/var/lib/dbus/machine-id"))
                {
                    result = File.ReadAllText("/var/lib/dbus/machine-id");
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn("Can't get system id > {0}", e.Message);
        }

        if (!string.IsNullOrWhiteSpace(result))
            return result;

        var path = Path.Combine(AppContext.BaseDirectory, "machine.id");
        try
        {
            result = File.ReadAllText(path).Trim();
        }
        catch (Exception)
        {
            // No file yet, or it cannot be read: a new id is made below.
        }

        if (string.IsNullOrWhiteSpace(result))
        {
            result = Guid.NewGuid().ToString();
            try
            {
                File.WriteAllText(path, result);
            }
            catch (Exception e)
            {
                Log.Warn("Can't store generated machine id, it will change on restart > {0}", e.Message);
            }
        }

        Log.Warn("Can't get machine id. System will using generated id from {0}", path);
        return result;
    }

    private readonly string _configFile;
    private readonly IConfigurationRoot _settings;
}