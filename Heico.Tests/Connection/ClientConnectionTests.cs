using System.Net;
using System.Net.Sockets;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;
using Heico.Server;
using Heico.Server.Router;
using Heico.Tests.Protocol;

namespace Heico.Tests.Connection;

public sealed class ClientConnectionTests : IDisposable
{
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(10));
    private AgentServer? _listener;
    private TestRunner? _runner;

    public void Dispose()
    {
        _runner?.Dispose();
        _listener?.Dispose();
        _timeout.Dispose();
    }

    [Fact]
    public async Task Connection_IsCountedByTheServer()
    {
        var serverConfig = TestConfig.Server();
        _listener = new AgentServer(serverConfig);

        _runner = await TestRunner.ConnectAsync(TestConfig.Client(serverConfig.ServerPort));

        Assert.True(_runner.IsConnected);
        await Wait.UntilAsync(() => _listener.Runners.Count == 1, "the server counts the runner");
    }

    [Fact]
    public async Task Connection_WithAnotherSecret_IsRefusedBeforeTls()
    {
        var serverConfig = TestConfig.Server();
        _listener = new AgentServer(serverConfig);
        var clientConfig = TestConfig.Client(serverConfig.ServerPort, secret: "some other secret value");

        var error = await Assert.ThrowsAsync<ProtocolException>(() => TestRunner.ConnectAsync(clientConfig));

        Assert.Equal(ErrorCode.InvalidAuthorisationCode, error.Code);
        Assert.Empty(_listener.Runners);
    }

    [Fact]
    public async Task Connection_StaysConnectedBySendingHeartbeats()
    {
        var serverConfig = TestConfig.Server(heartbeatInterval: TimeSpan.FromMilliseconds(200));
        _listener = new AgentServer(serverConfig);
        var clientConfig = TestConfig.Client(serverConfig.ServerPort, heartbeatInterval: TimeSpan.FromMilliseconds(50));
        _runner = await TestRunner.ConnectAsync(clientConfig);
        await Wait.UntilAsync(() => _listener.Runners.Count == 1, "the server counts the runner");

        await Task.Delay(1000);

        Assert.True(_runner.IsConnected);
        Assert.Single(_listener.Runners);
    }

    [Fact]
    public async Task Connection_EndsWhenTheServerStops()
    {
        var serverConfig = TestConfig.Server();
        _listener = new AgentServer(serverConfig);
        _runner = await TestRunner.ConnectAsync(TestConfig.Client(serverConfig.ServerPort));

        _listener.Dispose();

        await Wait.UntilAsync(() => !_runner.IsConnected, "the runner notices the server is gone");
    }

    [Fact]
    public async Task Connection_RefusedByTheServer_ThrowsTheReason()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var refusing = RefuseOneAsync(server, ErrorCode.ServerBusy);

        var config = TestConfig.Client(((IPEndPoint)server.LocalEndpoint).Port);
        var error = await Assert.ThrowsAsync<ProtocolException>(() => TestRunner.ConnectAsync(config));

        Assert.Equal(ErrorCode.ServerBusy, error.Code);
        await refusing;
    }

    [Fact]
    public async Task Connection_RefusedWithAnUnknownCode_ThrowsUnknown()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var refusing = RefuseOneAsync(server, (ErrorCode)999);

        var config = TestConfig.Client(((IPEndPoint)server.LocalEndpoint).Port);
        var error = await Assert.ThrowsAsync<ProtocolException>(() => TestRunner.ConnectAsync(config));

        Assert.Equal(ErrorCode.Unknown, error.Code);
        await refusing;
    }

    [Fact]
    public async Task Connection_AnsweredWithSomethingElseThanAccept_Fails()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var answering = AnswerOneAsync(server, new Message(MessageType.Heartbeat));

        var config = TestConfig.Client(((IPEndPoint)server.LocalEndpoint).Port);
        await Assert.ThrowsAsync<InvalidDataException>(() => TestRunner.ConnectAsync(config));

        await answering;
    }

    [Fact]
    public async Task Connection_AcceptedWithAChallengeOfAWrongSize_Fails()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var answering = AnswerOneAsync(server, TestConnection.Raw(MessageType.AcceptInit, 0, new byte[16]));

        var config = TestConfig.Client(((IPEndPoint)server.LocalEndpoint).Port);
        await Assert.ThrowsAsync<InvalidDataException>(() => TestRunner.ConnectAsync(config));

        await answering;
    }

    [Fact]
    public async Task Connection_ToAServerThatStaysSilent_TimesOut()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var config = TestConfig.Client(((IPEndPoint)server.LocalEndpoint).Port, handshakeTimeout: TimeSpan.FromMilliseconds(300));
        var accepting = server.AcceptSocketAsync(_timeout.Token);

        var connecting = TestRunner.ConnectAsync(config);
        using var connection = new TestConnection(await accepting);
        await connection.ExpectAsync(MessageType.ClientInit, _timeout.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => connecting.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private Task RefuseOneAsync(TcpListener server, ErrorCode code)
    {
        return AnswerOneAsync(server, MessageFactory.Error(code));
    }

    private async Task AnswerOneAsync(TcpListener server, Message answer)
    {
        using var connection = new TestConnection(await server.AcceptSocketAsync(_timeout.Token));
        await connection.ExpectAsync(MessageType.ClientInit, _timeout.Token);
        await connection.SendAsync(answer, _timeout.Token);
    }
}
