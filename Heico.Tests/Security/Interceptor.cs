using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;
using Heico.Tests.Protocol;

namespace Heico.Tests.Security;

// A man in the middle between a runner and the real server. It passes the
// plaintext init and accept on, then ends the runner's TLS with its own
// certificate, opens its own TLS to the server and relays every decrypted byte:
//
//   runner <== TLS, interceptor's certificate ==> interceptor <== TLS, server's certificate ==> server
internal sealed class Interceptor : IDisposable
{
    public Interceptor(int serverPort, X509Certificate2 certificate)
    {
        _serverPort = serverPort;
        _certificate = certificate;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _running = Task.Run(RunAsync);
    }

    public int Port { get; }

    public void Dispose()
    {
        _stopping.Cancel();
        _listener.Stop();
        try
        {
            _running.Wait();
        }
        catch (Exception)
        {
        }

        _stopping.Dispose();
    }

    private async Task RunAsync()
    {
        var token = _stopping.Token;
        using var runner = new TestConnection(await _listener.AcceptSocketAsync(token));
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(IPAddress.Loopback, _serverPort, token);
        using var server = new TestConnection(socket);

        await server.SendAsync(Copy(await runner.ReadMessageAsync(token)), token);
        await runner.SendAsync(Copy(await server.ReadMessageAsync(token)), token);

        await Task.WhenAll(
            runner.StartServerTlsAsync(_certificate, token),
            server.StartClientTlsAsync(token));

        await Task.WhenAny(
            RelayAsync(runner.Tls!, server.Tls!, token),
            RelayAsync(server.Tls!, runner.Tls!, token));
    }

    private static PayloadMessage Copy(PayloadMessage message)
    {
        return TestConnection.Raw(message.Type, message.Extension, message.Payload.ToArray());
    }

    private static async Task RelayAsync(SslStream from, SslStream to, CancellationToken token)
    {
        try
        {
            await from.CopyToAsync(to, token);
        }
        catch
        {
        }
    }

    private readonly int _serverPort;
    private readonly X509Certificate2 _certificate;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _running;
}
