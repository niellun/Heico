using System.Net;
using System.Net.Sockets;
using Heico.Core.Common;
using Heico.Core.Logging;
using Heico.Core.Protocol;

namespace Heico.Server.Router;

public class AgentServer : IDisposable
{
    public AgentServer(ServerConfig config)
    {
        _disposed = new ManualResetEventSlim(false);
        _config = config;
        _source = new CancellationTokenSource();
        _token = _source.Token;
        _pending = new SlotTable<Connection>(config.MaxPending);
        _active = new SlotTable<Connection>(config.MaxAgents);
        _listener = new TcpListener(_config.ServerAddress, _config.ServerPort);
        _listener.Start();
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public void Dispose()
    {
        if (_source.IsCancellationRequested)
            return;

        Log.Debug("Disposing > pending: {0} active: {1}", _pending.Count, _active.Count);
        _source.Cancel();
        _listener.Stop();
        _acceptLoop.Wait();

        _disposed.Reset();
        if (_pending.Count != 0 || _active.Count != 0)
            _disposed.Wait();
        _disposed.Dispose();

        _source.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        Log.Info("Listening for agents on port {0}", ((IPEndPoint)_listener.LocalEndpoint).Port);
        while (true)
        {
            Socket socket;
            try
            {
                socket = await _listener.AcceptSocketAsync(_token);
            }
            catch (Exception) when (_token.IsCancellationRequested)
            {
                Log.Info("Stopped listening for agents");
                return;
            }
            catch (SocketException exception)
            {
                Log.Error("Can't accept connection > {0}", exception.Message);
                await Task.Delay(100, CancellationToken.None);
                continue;
            }
            
            var connection = new Connection(socket, _config, OnEstablished, OnDisconnected);
            Log.Verbose("Connection from {0}", connection.Endpoint);
            var slot = _pending.TryAdd(connection);
            if (slot < 0)
            {
                await connection.RejectAsync(ErrorCode.ServerBusy, _token);
                continue;
            }
            
            connection.HandshakeAsync(slot, _token);
        }
    }

    private bool OnEstablished(Connection connection)
    {
        var slot = _active.TryAdd(connection);
        if (slot < 0)
        {
            return false;
        }

        _pending.Remove(connection.Slot, connection);
        connection.Accept(slot);
        return true;
    }

    private void OnDisconnected(Connection connection)
    {
        if (connection.Accepted)
        {
            _active.Remove(connection.Slot, connection);
            Log.Debug("{0}: active client removed", connection.Marker);
        }
        else
        {
            _pending.Remove(connection.Slot, connection);
            Log.Debug("{0}: pending client removed", connection.Marker);
        }

        if (_token.IsCancellationRequested && _pending.Count == 0 && _active.Count == 0)
            _disposed.Set();
    }

    private readonly ManualResetEventSlim _disposed;
    private readonly ServerConfig _config;
    private readonly CancellationTokenSource _source;
    private readonly CancellationToken _token;
    private readonly SlotTable<Connection> _pending;
    private readonly SlotTable<Connection> _active;
    private readonly TcpListener _listener;
    private readonly Task _acceptLoop;
}