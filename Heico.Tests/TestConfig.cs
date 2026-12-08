using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Heico.Client;
using Heico.Server;
using Heico.Tests.Security;

namespace Heico.Tests;

// Configurations for tests. The configuration classes read everything from a
// settings file and cannot be changed afterwards, so each test gets a small
// settings file of its own, written with the values it needs.
internal static class TestConfig
{
    // The secret every test server and runner shares unless a test sets another.
    public const string Secret = "correct horse battery staple";

    // Each run writes its files into a directory of its own.
    private static readonly string Directory = System.IO.Directory.CreateTempSubdirectory("heico-test-config-").FullName;

    // A server on the given port, or on a free one when none is given, so
    // that tests running side by side never collide. The port in use is
    // config.ServerPort.
    public static ServerConfig Server(
        int? port = null,
        int maxPending = 100,
        int maxAgents = 100,
        TimeSpan? handshakeTimeout = null,
        TimeSpan? heartbeatInterval = null,
        string secret = Secret,
        TimeSpan? initTimeout = null)
    {
        var file = Write(new
        {
            LogLevel = "Debug",
            Server = new
            {
                Secret = secret,
                Address = "127.0.0.1",
                Port = port ?? FreePort(),
                MaxPending = maxPending,
                MaxAgents = maxAgents,
                InitTimeout = initTimeout ?? TimeSpan.FromSeconds(2),
                HandshakeTimeout = handshakeTimeout ?? TimeSpan.FromSeconds(10),
                HeartbeatInterval = heartbeatInterval ?? TimeSpan.FromSeconds(5)
            }
        });

        return new ServerConfig(file, TestCertificates.Server);
    }

    // A runner that connects to a server on this computer. The reconnect
    // delays are short: the defaults (a second and more) would make tests slow.
    public static ClientConfig Client(
        int port,
        TimeSpan? heartbeatInterval = null,
        string secret = Secret,
        string llamaUrl = "http://127.0.0.1:8080",
        TimeSpan? handshakeTimeout = null)
    {
        var file = Write(new
        {
            LogLevel = "Debug",
            Server = new
            {
                Secret = secret,
                Address = "127.0.0.1",
                Port = port,
                HandshakeTimeout = handshakeTimeout ?? TimeSpan.FromSeconds(10),
                HeartbeatInterval = heartbeatInterval ?? TimeSpan.FromSeconds(5),
                ReconnectMinDelay = TimeSpan.FromMilliseconds(20),
                ReconnectMaxDelay = TimeSpan.FromMilliseconds(80)
            },
            Client = new
            {
                Name = "log-test",
                Type = "test-box"
            },
            Llama = new
            {
                BaseUrl = llamaUrl
            }
        });

        return new ClientConfig(file);
    }

    // Asks the system for a port nobody listens on. The port is released
    // again at once, so another program could take it before the test server
    // does; on a test machine that is unlikely enough to accept.
    public static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    // Writes the settings as a JSON file and returns its full path. The
    // configuration classes accept a full path as well as a file name.
    private static string Write(object settings)
    {
        var file = Path.Combine(Directory, Guid.NewGuid() + ".json");
        File.WriteAllText(file, JsonSerializer.Serialize(settings));
        return file;
    }
}
