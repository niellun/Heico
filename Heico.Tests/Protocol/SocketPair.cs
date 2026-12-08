using System.Net;
using System.Net.Sockets;

namespace Heico.Tests.Protocol;

internal sealed class SocketPair : IDisposable
{
    private SocketPair(Socket left, Socket right)
    {
        Left = left;
        Right = right;
    }

    public Socket Left { get; }

    public Socket Right { get; }

    public static async Task<SocketPair> ConnectAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        var left = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        var connecting = left.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
        var right = await listener.AcceptSocketAsync();
        await connecting;

        return new SocketPair(left, right);
    }

    public async Task SendAsync(byte[] bytes)
    {
        await using var stream = new NetworkStream(Left, ownsSocket: false);
        await stream.WriteAsync(bytes);
    }

    public async Task<byte[]> ReceiveAsync(int count)
    {
        var bytes = new byte[count];
        await using var stream = new NetworkStream(Right, ownsSocket: false);
        await stream.ReadExactlyAsync(bytes);
        return bytes;
    }

    public void Dispose()
    {
        Left.Dispose();
        Right.Dispose();
    }
}
