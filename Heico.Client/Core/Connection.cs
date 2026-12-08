using System.Net.Security;
using System.Net.Sockets;
using System.Security;
using System.Security.Cryptography;
using Heico.Core.Common;
using Heico.Core.Logging;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;

namespace Heico.Client.Core;

public sealed class Connection : ConnectionBase
{
    public Connection(Socket socket, ClientConfig config, Action onEstablished) : base(socket)
    {
        _config = config;
        _onEstablished = onEstablished;
    }

    public async Task RunAsync(CancellationToken token)
    {
        try
        {
            await HandshakeAsync(token);
            _onEstablished();
            Log.Info("Connected to server {0}:{1}", _config.ServerAddress, _config.ServerPort);
            await ListenAsync(token);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
        }
        catch (ProtocolException exception)
        {
            Log.Error("Rejected > {0}", exception.Message);
        }
        catch (OperationCanceledException)
        {
            Log.Warn("Connection time out");
        }
        catch (EndOfStreamException)
        {
            Log.Info("Connection closed by server");
        }
        catch (Exception e)
        {
            Log.Error("Connection error > {0}", e.Message);
        }
        finally
        {
            Dispose();
        }
    }

    public async Task HandshakeAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(_config.HandshakeTimeout);

        var init = new ClientInit(_config.Protocol, _config, _config.ClientName, _config.ClientType, _config.ClientId,
            _config.AuthorisationCode);
        await SendAsync(init, deadline.Token);

        var challenge = await ExpectAsync(MessageType.AcceptInit, deadline.Token);
        if (challenge.Size != ChallengeSize)
            throw new InvalidDataException($"Wrong challenge size > expected {ChallengeSize} get {challenge.Size}");

        var tlsOptions = new SslClientAuthenticationOptions
        {
            TargetHost = _config.ServerAddress.ToString(),
            // Self-signed certificate, the server is verified by its proof after TLS
            RemoteCertificateValidationCallback = (_, _, _, _) => true
        };

        var tls = StartTls();
        await tls.AuthenticateAsClientAsync(tlsOptions, deadline.Token);
        Log.Debug("TLS established > {0}", tls.SslProtocol);

        if (tls.RemoteCertificate == null)
            throw new SecurityException("Can't establish secure channel > remote certificate is empty");

        var certHash = SHA256.HashData(tls.RemoteCertificate.GetRawCertData());
        var pc = MessageFactory.ProofChallange(ChallengeSize,
            HMACSHA256.HashSizeInBytes,
            _config.TlsCode,
            certHash,
            challenge.Payload.Span);
        await SendAsync(pc, deadline.Token);

        var reply = await ExpectAsync(MessageType.AcceptProof, deadline.Token);
        if (Proof.Check(reply.Payload.Span, _config.TlsCode, certHash, pc.Challenge))
            return;

        await SendAsync(MessageFactory.Error(ErrorCode.AuthenticationFailed), deadline.Token);
        throw new SecurityException("Can't establish secure channel > server authentication failed");
    }

    public async Task ListenAsync(CancellationToken token)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var first = await Task.WhenAny(ReceiveAsync(stop.Token), HeartbeatAsync(stop.Token));
        await stop.CancelAsync();
        await first;
    }

    private async Task<PayloadMessage> ExpectAsync(MessageType type, CancellationToken token)
    {
        var message = await ReadMessageAsync(token);
        if (message.Type == MessageType.Error)
            throw new ProtocolException(ToErrorCode(message.Extension));
        if (message.Type != type)
            throw new InvalidDataException($"Message type mismatch > expected {type} get {message.Type}");
        return message;
    }

    private async Task HeartbeatAsync(CancellationToken token)
    {
        while (true)
        {
            await Task.Delay(_config.HeartbeatInterval, token);
            await SendAsync(new Message(MessageType.Heartbeat), token);
            Log.Verbose("Heartbeat sent");
        }
    }

    protected override Task HandleAsync(PayloadMessage message, CancellationToken token)
    {
        switch (message.Type)
        {
            case MessageType.Error:
                throw new ProtocolException(ToErrorCode(message.Extension));

            default:
                Log.Warn("Unexpected message type > {0}", message.Type);
                break;
        }

        return Task.CompletedTask;
    }

    private readonly ClientConfig _config;

    private readonly Action _onEstablished;
}