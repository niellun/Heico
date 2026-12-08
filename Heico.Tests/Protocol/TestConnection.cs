using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;

namespace Heico.Tests.Protocol;

internal sealed class TestConnection : ConnectionBase
{
    public TestConnection(Socket socket) : base(socket)
    {
    }

    public SslStream? Tls { get; private set; }

    public static async Task<T> RoundTripAsync<T>(Message message) where T : PackMesssage
    {
        using var pair = await SocketPair.ConnectAsync();
        using var sender = new TestConnection(pair.Left);
        using var receiver = new TestConnection(pair.Right);

        await sender.SendAsync(message, CancellationToken.None);
        var received = await receiver.ExpectAsync(message.Type, CancellationToken.None);
        return Decode<T>(received);
    }

    public static T Decode<T>(PayloadMessage message) where T : PackMesssage
    {
        return message.Unpack<T>(message.Type);
    }

    public static ErrorCode ErrorOf(PayloadMessage message)
    {
        Assert.Equal(MessageType.Error, message.Type);
        return ToErrorCode(message.Extension);
    }

    public static byte[] Proof(byte[] secret, byte[] certHash, ReadOnlySpan<byte> challenge)
    {
        var proof = new byte[HMACSHA256.HashSizeInBytes];
        Core.Common.Proof.Compute(proof, secret, certHash, challenge);
        return proof;
    }

    public static bool IsValidProof(ReadOnlySpan<byte> proof, byte[] secret, byte[] certHash, ReadOnlySpan<byte> challenge)
    {
        return Core.Common.Proof.Check(proof, secret, certHash, challenge);
    }

    public static PayloadMessage Raw(MessageType type, uint extension, byte[] payload)
    {
        var message = new PayloadMessage(type, (ushort)payload.Length, extension);
        payload.CopyTo(message.Payload);
        return message;
    }

    public Task SendRawAsync(MessageType type, uint extension, byte[] payload, CancellationToken token)
    {
        return SendAsync(Raw(type, extension, payload), token);
    }

    public async Task SendBytesAsync(byte[] bytes, CancellationToken token)
    {
        await Socket.SendAsync(bytes, token);
    }

    public async Task<PayloadMessage> ExpectAsync(MessageType type, CancellationToken token)
    {
        var message = await ReadMessageAsync(token);
        if (message.Type == MessageType.Error && type != MessageType.Error)
            Assert.Fail($"Expected {type}, got an error: {ToErrorCode(message.Extension)}");
        Assert.Equal(type, message.Type);
        return message;
    }

    public async Task<ErrorCode> ReadErrorAsync(CancellationToken token)
    {
        return ErrorOf(await ReadMessageAsync(token));
    }

    public async Task StartClientTlsAsync(CancellationToken token)
    {
        Tls = StartTls();
        var options = new SslClientAuthenticationOptions
        {
            TargetHost = "localhost",
            RemoteCertificateValidationCallback = (_, _, _, _) => true
        };
        await Tls.AuthenticateAsClientAsync(options, token);
    }

    public async Task StartServerTlsAsync(X509Certificate2 certificate, CancellationToken token)
    {
        Tls = StartTls();
        await Tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, token);
    }

    protected override Task HandleAsync(PayloadMessage message, CancellationToken token)
    {
        return Task.CompletedTask;
    }
}
