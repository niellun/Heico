using System.Net.Sockets;
using Heico.Core.Common;
using Heico.Core.Logging;

namespace Heico.Client.Core;

public class Agent : IDisposable
{
    public Agent(ClientConfig config)
    {
        _config = config;
        _source = new CancellationTokenSource();
        _token = _source.Token;
        _delay = new ProgressiveDelay(config.ReconnectMinDelay, config.ReconnectMaxDelay);
        _connectLoop = Task.Run(ConnectLoopAsync);
    }

    public void Dispose()
    {
        if (_source.IsCancellationRequested)
            return;

        _source.Cancel();
        _connectLoop.Wait();
        _source.Dispose();
    }

    private async Task ConnectLoopAsync()
    {
        try
        {
            while (true)
            {
                await ConnectAsync();
                _token.ThrowIfCancellationRequested();

                var delay = _delay.Next();
                Log.Info("Reconnecting in {0} s", delay.TotalSeconds);
                await Task.Delay(delay, _token);
            }
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested)
        {
        }
    }

    private async Task ConnectAsync()
    {
        Log.Debug("Connecting to {0}:{1}", _config.ServerAddress, _config.ServerPort);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_token);
        timeout.CancelAfter(_config.HandshakeTimeout);

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(_config.ServerAddress, _config.ServerPort, timeout.Token);
        }
        catch (Exception e)
        {
            socket.Dispose();
            if (!_token.IsCancellationRequested)
                Log.Error("Can't connect > {0}", e is OperationCanceledException ? "time out" : e.Message);
            return;
        }

        await new Connection(socket, _config, _delay.Reset).RunAsync(_token);
    }

    private readonly ClientConfig _config;
    private readonly CancellationTokenSource _source;
    private readonly CancellationToken _token;
    private readonly ProgressiveDelay _delay;
    private readonly Task _connectLoop;
}
