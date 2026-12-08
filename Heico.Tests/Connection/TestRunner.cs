using System.Net.Sockets;
using Heico.Client;
using Heico.Client.Core;

namespace Heico.Tests.Connection;

internal sealed class TestRunner : IDisposable
{
    private TestRunner(Client.Core.Connection connection)
    {
        _connection = connection;
        _serving = Task.Run(() => _connection.ListenAsync(_stopping.Token));
    }

    public bool IsConnected => !_serving.IsCompleted;

    public static async Task<TestRunner> ConnectAsync(ClientConfig config)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(config.ServerAddress, config.ServerPort);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        var connection = new Client.Core.Connection(socket, config, () => { });
        try
        {
            await connection.HandshakeAsync(CancellationToken.None);
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        return new TestRunner(connection);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _stopping.Cancel();
        try
        {
            _serving.Wait();
        }
        catch (Exception)
        {
        }

        _connection.Dispose();
        _stopping.Dispose();
    }

    private readonly Client.Core.Connection _connection;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _serving;
    private bool _disposed;
}
