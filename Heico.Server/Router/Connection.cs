using System.Net.Sockets;
using System.Security.Cryptography;
using Heico.Core.Common;
using Heico.Core.Logging;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;

namespace Heico.Server.Router;

public sealed class Connection : ConnectionBase
{
    private const int RejectReadLimit = 1024;
    
    public int Slot { get; private set; }

    public bool Accepted { get; private set; }

    public ClientInfo Client { get; private set; }    

    public Connection(Socket socket, ServerConfig config, Func<Connection, bool> onEstablished, Action<Connection> onDisconnected) : base(socket)
    {
        _config = config;
        _onEstablished = onEstablished;
        _onDisconnected = onDisconnected;
        Slot = -1;
        Accepted = false;
        Client = new ClientInfo();
        Marker = $"[{Endpoint}]";
    }
    
    public void Accept(int slot)
    {   
        Marker = $"{slot} [{Endpoint}]";
        Log.Debug("{0}: accepted from pending {1}", Marker, Slot);
        Slot = slot;
        Accepted = true;
    }    

    public async Task RejectAsync(ErrorCode code, CancellationToken token)
    {
        Log.Warn("{0}: rejected > {1}", Marker, code.GetDescription());
        try
        {
            await SendAsync(MessageFactory.Error(code), token);
            Socket.Shutdown(SocketShutdown.Send);
            if (Socket.Available > 0)
                Socket.Receive(new byte[Math.Min(Socket.Available, RejectReadLimit)]);
        }
        catch (Exception)
        {
            // Ignore all exceptions, socket is closing
        }
        finally
        {
            Dispose();
        }
    }
    
    public async void HandshakeAsync(int slot, CancellationToken token)
    {
        Slot = slot;
        Marker = $"{Slot}* [{Endpoint}]";
        Log.Debug("{0}: accepted", Marker);

        try
        {
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                deadline.CancelAfter(_config.HandshakeTimeout);

                await InitAsync(deadline.Token);
                await AuthenticateAsync(deadline.Token);
            }

            if (!_onEstablished(this))
                throw new ProtocolException(ErrorCode.AgentLimitReached);

            Log.Info("{0}: connected", Marker);
            await ListenAsync(token);
        }
        catch (ProtocolException exception)
        {
            await RejectAsync(exception.Code, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            await RejectAsync(ErrorCode.ServerStopping, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            await RejectAsync(ErrorCode.HandshakeTimeout, token);
        }
        catch (EndOfStreamException) when (Accepted)
        {
            Log.Info("{0}: connection closed gracefully", Marker);
        }
        catch (Exception e)
        {
            if (Accepted)
                Log.Info("{0}: connection closed > {1}", Marker, e.Message);
            else
                Log.Info("{0}: handshake failed > {1}", Marker, e.Message);
            await RejectAsync(ErrorCode.UnexpectedError, token);
        }
        finally
        {
            Dispose();
            _onDisconnected(this);
        }
    }
    
    private async Task InitAsync(CancellationToken token)
    {
        PayloadMessage msg;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            timeout.CancelAfter(_config.InitTimeout);
            try
            {
                msg = await ReadHeaderAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                throw new ProtocolException(ErrorCode.InitTimeout);
            }

            if (msg.Type != MessageType.ClientInit)
                throw new ProtocolException(ErrorCode.InvalidInitCode);

            if (msg.Extension >> 16 != ClientInit.Magic)
                throw new ProtocolException(ErrorCode.InvalidInitMagic);

            if (msg.Size <= 0)
                throw new ProtocolException(ErrorCode.InvalidInitSize);

            if ((ushort)(msg.Extension & 0xFFFF) != _config.Protocol)
                throw new ProtocolException(ErrorCode.ProtocolMissmatch);

            await ReadPayloadAsync(msg, token);
        }

        var init = msg.Unpack<ClientInit>(MessageType.ClientInit);

        Log.Debug("{0}: {1}", Marker, init.ToString());

        if (!CryptographicOperations.FixedTimeEquals(init.Code, _config.AuthorisationCode))
            throw new ProtocolException(ErrorCode.InvalidAuthorisationCode);

        Client = init.Client;
    }

    private async Task AuthenticateAsync(CancellationToken token)
    {
        var challenge = MessageFactory.AcceptInit(ChallengeSize);
        await SendAsync(challenge, token);

        var tls = StartTls();
        await tls.AuthenticateAsServerAsync(_config.TlsOptions, token);
        Log.Debug("{0}: TLS established > {1}", Marker, tls.SslProtocol);
        
        var pc = (await ReadMessageAsync(token)).Unpack<ProofChallange>(MessageType.ClientProof, ErrorCode.ProofNotReceived);
        
        if(pc.Challenge.Length != ChallengeSize)
            throw new ProtocolException(ErrorCode.WrongChallengeSize);
        
        if (!Proof.Check(pc.Proof, _config.TlsCode, _config.CertHash, challenge.Payload.Span))
            throw new ProtocolException(ErrorCode.AuthenticationFailed);
        
        await SendAsync(MessageFactory.AcceptProof(HMACSHA256.HashSizeInBytes, _config.TlsCode, _config.CertHash, pc.Challenge), token);
    }

    private async Task ListenAsync(CancellationToken token)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(token);
        silence.CancelAfter(_config.HeartbeatInterval * 2);
        _silence = silence;
        try
        {
            while (true)
            {
                await HandleAsync(await ReadMessageAsync(silence.Token), token);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new ProtocolException(ErrorCode.HeartbeatTimeout);
        }
        finally
        {
            _silence = null;
        }
    }
    
    protected override Task HandleAsync(PayloadMessage message, CancellationToken token)
    {
        _silence?.CancelAfter(_config.HeartbeatInterval * 2);

        switch (message.Type)
        {
            case MessageType.Heartbeat:
                Log.Verbose("{0}: heartbeat", Marker);
                break;

            default:
                Log.Warn("{0}: unexpected message type > {1}", Marker, message.Type);
                break;
        }

        return Task.CompletedTask;
    }    
    
    public String Marker { get; private set; }

    private readonly ServerConfig _config;

    private readonly Func<Connection, bool> _onEstablished;

    private readonly Action<Connection> _onDisconnected;

    private CancellationTokenSource? _silence;
}
