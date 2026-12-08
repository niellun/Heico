using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;
using Heico.Server;
using Heico.Server.Router;
using Heico.Tests.Protocol;
using MessagePack;

namespace Heico.Tests.Connection;

public sealed class AgentServerTests : IDisposable
{
    private readonly List<TestConnection> _connections = [];
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(10));
    private AgentServer? _listener;
    private ServerConfig? _config;

    public void Dispose()
    {
        foreach (var connection in _connections)
            connection.Dispose();

        _listener?.Dispose();
        _timeout.Dispose();
    }

    [Fact]
    public async Task Runner_WithTheSameSecret_IsCounted()
    {
        var listener = StartListener();

        await ConnectRunnerAsync();

        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the runner is counted");
    }

    [Fact]
    public async Task Runner_WithAnotherSecret_IsRefusedAfterTls()
    {
        var listener = StartListener();
        var connection = await ConnectAsync();
        var accept = await InitAsync(connection, CreateInit(Authorization));

        var reply = await ProveAsync(connection, accept, CodeOf("some other secret value"));

        Assert.Equal(ErrorCode.AuthenticationFailed, TestConnection.ErrorOf(reply));
        Assert.Empty(listener.Runners);
    }

    [Fact]
    public async Task Runner_WithAProofForAnotherChallenge_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();
        var accept = await InitAsync(connection, CreateInit(Authorization));
        var otherChallenge = TestConnection.Raw(MessageType.AcceptInit, 0, RandomNumberGenerator.GetBytes(32));

        var reply = await ProveAsync(connection, otherChallenge, _config!.TlsCode);

        Assert.Equal(ErrorCode.AuthenticationFailed, TestConnection.ErrorOf(reply));
        Assert.NotEqual(accept.Payload.ToArray(), otherChallenge.Payload.ToArray());
    }

    [Fact]
    public async Task Server_ProvesItKnowsTheSecretForTheRunnersChallenge()
    {
        StartListener();
        var connection = await ConnectAsync();
        var accept = await InitAsync(connection, CreateInit(Authorization));
        var challenge = RandomNumberGenerator.GetBytes(32);

        var reply = await ProveAsync(connection, accept, _config!.TlsCode, challenge);

        Assert.Equal(MessageType.AcceptProof, reply.Type);
        Assert.True(TestConnection.IsValidProof(reply.Payload.Span, _config.TlsCode, CertHashOf(connection), challenge));
    }

    [Fact]
    public async Task Init_WithAnotherProtocolVersion_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();

        var init = CreateInit(Authorization);
        init.Extension = ((uint)ClientInit.Magic << 16) | (uint)(_config!.Protocol + 1);
        var reply = await InitAsync(connection, init);

        Assert.Equal(ErrorCode.ProtocolMissmatch, TestConnection.ErrorOf(reply));
    }

    [Fact]
    public async Task Init_WithoutTheMagic_IsRefusedBeforeItsPayloadIsRead()
    {
        StartListener();
        var connection = await ConnectAsync();

        await connection.SendRawAsync(MessageType.ClientInit, _config!.Protocol, [0xC1], _timeout.Token);

        Assert.Equal(ErrorCode.InvalidInitMagic, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Init_OfAnotherVersion_IsRefusedBeforeItsPayloadIsRead()
    {
        StartListener();
        var connection = await ConnectAsync();

        var extension = ((uint)ClientInit.Magic << 16) | (uint)(_config!.Protocol + 1);
        await connection.SendRawAsync(MessageType.ClientInit, extension, [0xC1], _timeout.Token);

        Assert.Equal(ErrorCode.ProtocolMissmatch, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task FirstMessage_ThatIsNotAnInit_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();

        await connection.SendAsync(new Message(MessageType.Heartbeat), _timeout.Token);

        Assert.Equal(ErrorCode.InvalidInitCode, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Init_WithoutAPayload_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();

        await connection.SendRawAsync(MessageType.ClientInit, InitExtension, [], _timeout.Token);

        Assert.Equal(ErrorCode.InvalidInitSize, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Init_WithACorrectHeaderButAMalformedPayload_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();

        await connection.SendRawAsync(MessageType.ClientInit, InitExtension, [0xC1], _timeout.Token);

        Assert.Equal(ErrorCode.DeserialisationError, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Connection_ThatSendsNoInitInTime_IsToldSo()
    {
        StartListener(initTimeout: TimeSpan.FromMilliseconds(200));
        var connection = await ConnectAsync();

        Assert.Equal(ErrorCode.InitTimeout, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Connection_ThatSendsHalfAHeader_IsToldSoAfterTheInitTimeout()
    {
        StartListener(initTimeout: TimeSpan.FromMilliseconds(200));
        var connection = await ConnectAsync();

        await connection.SendBytesAsync([(byte)MessageType.ClientInit, 0x48, 0x45], _timeout.Token);

        Assert.Equal(ErrorCode.InitTimeout, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Client_WithAWrongAuthorisationCode_IsRefusedBeforeTls()
    {
        var listener = StartListener();
        var connection = await ConnectAsync();

        var reply = await InitAsync(connection, CreateInit(RandomNumberGenerator.GetBytes(32)));

        Assert.Equal(ErrorCode.InvalidAuthorisationCode, TestConnection.ErrorOf(reply));
        Assert.Empty(listener.Runners);
    }

    [Fact]
    public async Task Client_WithoutAnAuthorisationCode_IsRefusedBeforeTls()
    {
        StartListener();
        var connection = await ConnectAsync();

        var reply = await InitAsync(connection, CreateInit(null!));

        Assert.Equal(ErrorCode.InvalidAuthorisationCode, TestConnection.ErrorOf(reply));
    }

    [Fact]
    public async Task Connection_OverThePendingLimit_IsRefusedAtOnce()
    {
        StartListener(maxPending: 1);

        await ConnectAsync();
        var connection = await ConnectAsync();

        Assert.Equal(ErrorCode.ServerBusy, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Connection_OverThePendingLimit_ThatSentItsInit_StillGetsTheErrorCode()
    {
        StartListener(maxPending: 1);
        await ConnectAsync();

        var connection = await ConnectAsync();
        var reply = await InitAsync(connection, CreateInit(Authorization));

        Assert.Equal(ErrorCode.ServerBusy, TestConnection.ErrorOf(reply));
    }

    [Fact]
    public async Task PendingSlot_IsFreeAgainAfterTheInitTimeout()
    {
        StartListener(maxPending: 1, initTimeout: TimeSpan.FromMilliseconds(200));

        await ConnectAsync();
        await Task.Delay(400, _timeout.Token);

        var reply = await InitAsync(await ConnectAsync(), CreateInit(Authorization));
        Assert.Equal(MessageType.AcceptInit, reply.Type);
    }

    [Fact]
    public async Task Runners_DoNotUsePendingSlots()
    {
        StartListener(maxPending: 1);

        await ConnectRunnerAsync();
        await Wait.UntilAsync(() => _listener!.Runners.Count == 1, "the runner is counted");

        var reply = await InitAsync(await ConnectAsync(), CreateInit(Authorization));
        Assert.Equal(MessageType.AcceptInit, reply.Type);
    }

    [Fact]
    public async Task Runner_OverTheAgentLimit_IsRefusedAfterTheHandshake()
    {
        var listener = StartListener(maxAgents: 1);
        await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the first runner is counted");

        var runner = await ConnectRunnerAsync();

        Assert.Equal(ErrorCode.AgentLimitReached, await runner.ReadErrorAsync(_timeout.Token));
        Assert.Single(listener.Runners);
    }

    [Fact]
    public async Task AgentSlot_IsFreeAgainAfterTheRunnerLeaves()
    {
        var listener = StartListener(maxAgents: 1);
        var first = await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the first runner is counted");

        first.Dispose();
        await Wait.UntilAsync(() => listener.Runners.Count == 0, "the server notices the runner left");

        await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the second runner is counted");
    }

    [Fact]
    public async Task Connection_ThatStallsAfterItsInitHeader_IsRefusedAfterTheHandshakeTimeout()
    {
        StartListener(handshakeTimeout: TimeSpan.FromMilliseconds(300));
        var connection = await ConnectAsync();

        await connection.SendBytesAsync([(byte)MessageType.ClientInit, 0x48, 0x45, 0x00, (byte)_config!.Protocol, 0x00, 100], _timeout.Token);

        Assert.Equal(ErrorCode.HandshakeTimeout, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Runner_ThatSendsNoProof_IsRefusedAfterTheHandshakeTimeout()
    {
        StartListener(handshakeTimeout: TimeSpan.FromMilliseconds(500));
        var connection = await ConnectAsync();
        await InitAsync(connection, CreateInit(Authorization));
        await connection.StartClientTlsAsync(_timeout.Token);

        Assert.Equal(ErrorCode.HandshakeTimeout, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task RefusedInit_FreesItsPendingSlot()
    {
        StartListener(maxPending: 1);

        var stranger = await ConnectAsync();
        await stranger.SendRawAsync(MessageType.ClientInit, 0, [1], _timeout.Token);
        await stranger.ReadErrorAsync(_timeout.Token);

        await Wait.UntilAsync(() => _listener!.PendingCount() == 0, "the slot is freed");
        var reply = await InitAsync(await ConnectAsync(), CreateInit(Authorization));
        Assert.Equal(MessageType.AcceptInit, reply.Type);
    }

    [Fact]
    public async Task Runner_SendingAnotherMessageInsteadOfItsProof_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();
        await InitAsync(connection, CreateInit(Authorization));
        await connection.StartClientTlsAsync(_timeout.Token);

        await connection.SendAsync(new Message(MessageType.Heartbeat), _timeout.Token);

        Assert.Equal(ErrorCode.ProofNotReceived, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(33)]
    public async Task Runner_WithAChallengeOfAWrongSize_IsRefused(int size)
    {
        StartListener();
        var connection = await ConnectAsync();
        var accept = await InitAsync(connection, CreateInit(Authorization));

        var reply = await ProveAsync(connection, accept, _config!.TlsCode, new byte[size]);

        Assert.Equal(ErrorCode.WrongChallengeSize, TestConnection.ErrorOf(reply));
    }

    [Theory]
    [InlineData(new byte[] { 0xC1 })]
    [InlineData(new byte[] { 0xC0 })]
    [InlineData(new byte[] { 0x93, 0xC0, 0xC4 })]
    public async Task Runner_WithAMalformedProof_IsRefused(byte[] payload)
    {
        StartListener();
        var connection = await ConnectAsync();
        await InitAsync(connection, CreateInit(Authorization));
        await connection.StartClientTlsAsync(_timeout.Token);

        await connection.SendRawAsync(MessageType.ClientProof, 0, payload, _timeout.Token);

        Assert.Equal(ErrorCode.DeserialisationError, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Runner_WithAProofMissingItsFields_IsRefused()
    {
        StartListener();
        var connection = await ConnectAsync();
        await InitAsync(connection, CreateInit(Authorization));
        await connection.StartClientTlsAsync(_timeout.Token);

        await connection.SendRawAsync(MessageType.ClientProof, 0, MessagePackSerializer.Serialize(new ProofChallange()), _timeout.Token);

        Assert.Equal(ErrorCode.WrongChallengeSize, await connection.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Runner_ThatStopsSendingHeartbeats_IsDropped()
    {
        var listener = StartListener(heartbeatInterval: TimeSpan.FromMilliseconds(100));
        var runner = await ConnectRunnerAsync();

        Assert.Equal(ErrorCode.HeartbeatTimeout, await runner.ReadErrorAsync(_timeout.Token));
        await Wait.UntilAsync(() => listener.Runners.Count == 0, "the silent runner is no longer counted");
    }

    [Fact]
    public async Task Runner_ThatKeepsSendingHeartbeats_StaysConnected()
    {
        var listener = StartListener(heartbeatInterval: TimeSpan.FromMilliseconds(200));
        var connection = await ConnectRunnerAsync();

        for (var i = 0; i < 20; i++)
        {
            await connection.SendAsync(new Message(MessageType.Heartbeat), _timeout.Token);
            await Task.Delay(50, _timeout.Token);
        }

        Assert.Single(listener.Runners);
    }

    [Fact]
    public async Task Runner_SendingAnUnexpectedMessage_StaysConnected()
    {
        var listener = StartListener();
        var connection = await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the runner is counted");

        await connection.SendRawAsync(MessageType.AcceptInit, 0, new byte[32], _timeout.Token);
        await connection.SendAsync(new Message(MessageType.Heartbeat), _timeout.Token);
        await Task.Delay(200, _timeout.Token);

        Assert.Single(listener.Runners);
    }

    [Fact]
    public async Task Runner_SendingAnUnknownMessageType_StaysConnected()
    {
        var listener = StartListener();
        var connection = await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the runner is counted");

        await connection.SendRawAsync((MessageType)0xEE, 0, [1, 2, 3], _timeout.Token);
        await connection.SendAsync(new Message(MessageType.Heartbeat), _timeout.Token);
        await Task.Delay(200, _timeout.Token);

        Assert.Single(listener.Runners);
    }

    [Fact]
    public async Task Dispose_TellsConnectedRunnersThatTheServerStops()
    {
        var listener = StartListener();
        var runner = await ConnectRunnerAsync();
        await Wait.UntilAsync(() => listener.Runners.Count == 1, "the runner is counted");

        listener.Dispose();

        Assert.Empty(listener.Runners);
        Assert.Equal(ErrorCode.ServerStopping, await runner.ReadErrorAsync(_timeout.Token));
    }

    [Fact]
    public async Task Dispose_TellsPendingConnectionsThatTheServerStops()
    {
        var listener = StartListener();
        var connection = await ConnectAsync();
        await Wait.UntilAsync(() => listener.PendingCount() == 1, "the connection is pending");

        listener.Dispose();

        Assert.Equal(0, listener.PendingCount());
        Assert.Equal(ErrorCode.ServerStopping, await connection.ReadErrorAsync(_timeout.Token));
    }

    private byte[] Authorization => _config!.AuthorisationCode;

    private uint InitExtension => ((uint)ClientInit.Magic << 16) | _config!.Protocol;

    private ClientInit CreateInit(byte[] authorization)
    {
        return new ClientInit(_config!.Protocol, new ClientInfo(_config!, "test-runner", "test-box", Guid.Empty), authorization);
    }

    private static byte[] CodeOf(string secret)
    {
        return TestConfig.Client(0, secret: secret).TlsCode;
    }

    private static byte[] CertHashOf(TestConnection connection)
    {
        return SHA256.HashData(connection.Tls!.RemoteCertificate!.GetRawCertData());
    }

    private AgentServer StartListener(int maxPending = 100, int maxAgents = 100, TimeSpan? handshakeTimeout = null, TimeSpan? heartbeatInterval = null, TimeSpan? initTimeout = null)
    {
        _config = TestConfig.Server(maxPending: maxPending, maxAgents: maxAgents, handshakeTimeout: handshakeTimeout, heartbeatInterval: heartbeatInterval, initTimeout: initTimeout);
        _listener = new AgentServer(_config);
        return _listener;
    }

    private async Task<TestConnection> ConnectAsync()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(IPAddress.Loopback, _config!.ServerPort, _timeout.Token);
        var connection = new TestConnection(socket);
        _connections.Add(connection);
        return connection;
    }

    private async Task<PayloadMessage> InitAsync(TestConnection connection, ClientInit init)
    {
        await connection.SendAsync(init, _timeout.Token);
        return await connection.ReadMessageAsync(_timeout.Token);
    }

    private async Task<PayloadMessage> ProveAsync(TestConnection connection, PayloadMessage accept, byte[] tlsCode, byte[]? challenge = null)
    {
        Assert.Equal(MessageType.AcceptInit, accept.Type);
        await connection.StartClientTlsAsync(_timeout.Token);

        var proof = TestConnection.Proof(tlsCode, CertHashOf(connection), accept.Payload.Span);
        await connection.SendAsync(new ProofChallange(proof, challenge ?? RandomNumberGenerator.GetBytes(32)), _timeout.Token);
        return await connection.ReadMessageAsync(_timeout.Token);
    }

    private async Task<TestConnection> ConnectRunnerAsync()
    {
        var connection = await ConnectAsync();
        var accept = await InitAsync(connection, CreateInit(Authorization));
        var reply = await ProveAsync(connection, accept, _config!.TlsCode);
        Assert.Equal(MessageType.AcceptProof, reply.Type);
        return connection;
    }
}
