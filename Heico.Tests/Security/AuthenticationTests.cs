using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Security.Cryptography;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;
using Heico.Server;
using Heico.Server.Router;
using Heico.Tests.Connection;
using Heico.Tests.Protocol;

namespace Heico.Tests.Security;

public sealed class AuthenticationTests : IDisposable
{
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(10));

    public void Dispose()
    {
        _timeout.Dispose();
    }

    [Fact]
    public void Proof_IsTheSameForTheSameInput()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var certHash = RandomNumberGenerator.GetBytes(32);
        var challenge = RandomNumberGenerator.GetBytes(32);

        var proof = TestConnection.Proof(secret, certHash, challenge);

        Assert.Equal(32, proof.Length);
        Assert.Equal(proof, TestConnection.Proof(secret, certHash, challenge));
        Assert.True(TestConnection.IsValidProof(proof, secret, certHash, challenge));
    }

    [Fact]
    public void Proof_IsHmacOfCertificateHashAndChallenge()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var certHash = RandomNumberGenerator.GetBytes(32);
        var challenge = RandomNumberGenerator.GetBytes(32);

        Assert.Equal(HMACSHA256.HashData(secret, certHash.Concat(challenge).ToArray()), TestConnection.Proof(secret, certHash, challenge));
    }

    [Fact]
    public void Proof_DependsOnSecretCertificateAndChallenge()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var certHash = RandomNumberGenerator.GetBytes(32);
        var challenge = RandomNumberGenerator.GetBytes(32);
        var proof = TestConnection.Proof(secret, certHash, challenge);

        Assert.False(TestConnection.IsValidProof(proof, RandomNumberGenerator.GetBytes(32), certHash, challenge));
        Assert.False(TestConnection.IsValidProof(proof, secret, RandomNumberGenerator.GetBytes(32), challenge));
        Assert.False(TestConnection.IsValidProof(proof, secret, certHash, RandomNumberGenerator.GetBytes(32)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(33)]
    public void Proof_OfAnotherLength_IsNotValid(int length)
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var certHash = RandomNumberGenerator.GetBytes(32);
        var challenge = RandomNumberGenerator.GetBytes(32);
        var proof = TestConnection.Proof(secret, certHash, challenge);
        var other = new byte[length];
        proof.AsSpan(0, Math.Min(length, proof.Length)).CopyTo(other);

        Assert.False(TestConnection.IsValidProof(other, secret, certHash, challenge));
    }

    [Fact]
    public async Task ServerThatDoesNotKnowTheSecret_IsRejectedByTheClient()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var config = TestConfig.Client(((IPEndPoint)listener.LocalEndpoint).Port);
        var fakeServer = FakeServerAsync(listener, (_, _) => RandomNumberGenerator.GetBytes(32));

        await Assert.ThrowsAsync<SecurityException>(() => TestRunner.ConnectAsync(config));

        Assert.Equal(ErrorCode.AuthenticationFailed, await fakeServer);
    }

    [Fact]
    public async Task ServerWithTheSecretButAProofForAnotherCertificate_IsRejectedByTheClient()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var config = TestConfig.Client(((IPEndPoint)listener.LocalEndpoint).Port);
        var otherCertHash = SHA256.HashData(TestCertificates.Interceptor.GetRawCertData());
        var fakeServer = FakeServerAsync(listener, (_, challenge) => TestConnection.Proof(config.TlsCode, otherCertHash, challenge));

        await Assert.ThrowsAsync<SecurityException>(() => TestRunner.ConnectAsync(config));

        Assert.Equal(ErrorCode.AuthenticationFailed, await fakeServer);
    }

    [Fact]
    public async Task ServerWithTheSecret_IsAcceptedByTheClient()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var config = TestConfig.Client(((IPEndPoint)listener.LocalEndpoint).Port);
        var certHash = SHA256.HashData(TestCertificates.Server.GetRawCertData());
        _ = FakeServerAsync(listener, (_, challenge) => TestConnection.Proof(config.TlsCode, certHash, challenge));

        using var runner = await TestRunner.ConnectAsync(config);

        Assert.True(runner.IsConnected);
    }

    [Fact]
    public async Task Interceptor_IsDetectedEvenThoughBothEndsKnowTheSecret()
    {
        var serverConfig = TestConfig.Server();
        using var server = new AgentServer(serverConfig);
        using var interceptor = new Interceptor(serverConfig.ServerPort, TestCertificates.Interceptor);
        var config = TestConfig.Client(interceptor.Port);

        var error = await Assert.ThrowsAsync<ProtocolException>(() => TestRunner.ConnectAsync(config));

        Assert.Equal(ErrorCode.AuthenticationFailed, error.Code);
        Assert.Empty(server.Runners);
    }

    private async Task<ErrorCode> FakeServerAsync(TcpListener listener, Func<byte[], byte[], byte[]> answer)
    {
        using var connection = new TestConnection(await listener.AcceptSocketAsync(_timeout.Token));
        await connection.ExpectAsync(MessageType.ClientInit, _timeout.Token);

        var challenge = MessageFactory.AcceptInit(32);
        await connection.SendAsync(challenge, _timeout.Token);
        await connection.StartServerTlsAsync(TestCertificates.Server, _timeout.Token);

        var proof = TestConnection.Decode<ProofChallange>(await connection.ExpectAsync(MessageType.ClientProof, _timeout.Token));
        var reply = answer(proof.Proof, proof.Challenge);
        await connection.SendRawAsync(MessageType.AcceptProof, 0, reply, _timeout.Token);

        try
        {
            return await connection.ReadErrorAsync(_timeout.Token);
        }
        catch (EndOfStreamException)
        {
            return ErrorCode.Unknown;
        }
    }
}
