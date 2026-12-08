using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Heico.Core.Protocol;

public abstract class ConnectionBase : IDisposable
{
    public string Endpoint { get; }    
    
    protected ConnectionBase(Socket socket)
    {
        Socket = socket;
        Socket.NoDelay = true;
        _network = new NetworkStream(Socket);
        _stream = _network;
        
        Endpoint = socket.RemoteEndPoint is IPEndPoint ep
            ? (ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address).ToString()
            : "<unknown>";
    }
    
    public void Dispose()
    {
        _tls?.Dispose();
        _network.Dispose();
        Socket.Dispose();
    }
    
    public async Task<PayloadMessage> ReadHeaderAsync(CancellationToken token)
    {
        var header = new byte[Message.HeaderSize];
        await _stream.ReadExactlyAsync(header, token);
        return new PayloadMessage(header);
    }

    public async Task ReadPayloadAsync(PayloadMessage message, CancellationToken token)
    {
        await _stream.ReadExactlyAsync(message.Payload, token);
    }

    public async Task<PayloadMessage> ReadMessageAsync(CancellationToken token)
    {
        var result = await ReadHeaderAsync(token);
        await ReadPayloadAsync(result, token);
        return result;
    }    
    
    public async Task SendAsync(Message message, CancellationToken token)
    { 
        // Get frame before locking for heavy serializations
        var frame = message.Frame();
        await _sending.WaitAsync(token);
        try
        {
            await _stream.WriteAsync(frame, CancellationToken.None);
            await _stream.FlushAsync(CancellationToken.None);
        }
        finally
        {
            _sending.Release();
        }
    }
    
    protected SslStream StartTls()
    {
        _tls = new SslStream(_network);
        _stream = _tls;
        return _tls;
    }

    protected async Task ReceiveAsync(CancellationToken token)
    {
        while (true)
        {
            var message = await ReadMessageAsync(token);
            await HandleAsync(message, token);
        }
    }

    protected abstract Task HandleAsync(PayloadMessage message, CancellationToken token);

    protected static ErrorCode ToErrorCode(uint value)
    {
        return value <= (uint)short.MaxValue && Enum.IsDefined((ErrorCode)value) ? (ErrorCode)value : ErrorCode.Unknown;
    }
    
    protected const int ChallengeSize = HMACSHA256.HashSizeInBytes;

    private readonly SemaphoreSlim _sending = new(1, 1);

    protected readonly Socket Socket;      
    
    private readonly NetworkStream _network;

    private Stream _stream;

    private SslStream? _tls;
}
