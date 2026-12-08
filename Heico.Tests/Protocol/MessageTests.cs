using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;
using MessagePack;

namespace Heico.Tests.Protocol;

public sealed class MessageTests
{
    public static TheoryData<Message> AllMessages => new()
    {
        new ClientInit(3, new ClientInfo { Name = "studio" }, [1, 2]),
        MessageFactory.AcceptInit(32),
        new ProofChallange([4, 5], [6, 7, 8]),
        TestConnection.Raw(MessageType.AcceptProof, 0, [9, 10]),
        new Message(MessageType.Heartbeat),
        MessageFactory.Error(ErrorCode.AgentLimitReached)
    };

    [Theory]
    [MemberData(nameof(AllMessages))]
    public async Task Message_IsReceivedAsSent(Message sent)
    {
        var sentFrame = await FrameOfAsync(sent);
        using var pair = await SocketPair.ConnectAsync();
        using var receiver = new TestConnection(pair.Right);
        await pair.SendAsync(sentFrame);
        var received = await receiver.ReadMessageAsync(CancellationToken.None);

        var payloadType = PayloadTypeOf(sent.Type);
        Assert.IsAssignableFrom(payloadType, sent);
        if (payloadType.IsDefined(typeof(MessagePackObjectAttribute), false))
        {
            var decoded = (Message)typeof(TestConnection).GetMethod(nameof(TestConnection.Decode))!
                .MakeGenericMethod(payloadType)
                .Invoke(null, [received])!;
            Assert.IsType(payloadType, decoded);
            Assert.Equal(sentFrame, await FrameOfAsync(decoded));
        }
        else
        {
            Assert.Equal(sentFrame, FrameOf(received));
        }
    }

    [Fact]
    public void EveryMessageType_IsCovered()
    {
        var covered = AllMessages.Cast<object[]>().Select(row => ((Message)row[0]).Type).ToHashSet();

        Assert.All(Enum.GetValues<MessageType>(), type => Assert.Contains(type, covered));
    }

    [Fact]
    public void EveryMessageType_NamesAMessageClass()
    {
        Assert.All(Enum.GetValues<MessageType>(), type =>
        {
            var payloadType = PayloadTypeOf(type);
            Assert.True(typeof(Message).IsAssignableFrom(payloadType));
            Assert.True(payloadType == typeof(Message) || payloadType == typeof(PayloadMessage) || payloadType.IsDefined(typeof(MessagePackObjectAttribute), false));
        });
    }

    [Fact]
    public async Task ClientInit_SurvivesSendAndRead()
    {
        var sent = new ClientInit(7, new ClientInfo
        {
            Id = Guid.NewGuid(),
            VersionMajor = 1,
            VersionMinor = 23,
            Type = "mac-m2",
            Name = "studio",
            Machine = "ABC123"
        }, [1, 2, 3]);

        var received = await TestConnection.RoundTripAsync<ClientInit>(sent);

        Assert.Equal(sent.Extension, received.Extension);
        Assert.Equal(sent.Protocol, received.Protocol);
        Assert.Equal(sent.Client.Id, received.Client.Id);
        Assert.Equal(sent.Client.VersionMajor, received.Client.VersionMajor);
        Assert.Equal(sent.Client.VersionMinor, received.Client.VersionMinor);
        Assert.Equal(sent.Client.Type, received.Client.Type);
        Assert.Equal(sent.Client.Name, received.Client.Name);
        Assert.Equal(sent.Client.Machine, received.Client.Machine);
        Assert.Equal(sent.Code, received.Code);
    }

    [Fact]
    public async Task ClientInit_WithoutClientId_SurvivesSendAndRead()
    {
        var received = await TestConnection.RoundTripAsync<ClientInit>(new ClientInit(2, new ClientInfo(), [1]));

        Assert.Equal(Guid.Empty, received.Client.Id);
    }

    [Fact]
    public void ClientInit_PutsMagicAndProtocolIntoTheExtension()
    {
        var init = new ClientInit(0x0102, new ClientInfo(), []);

        Assert.Equal(ClientInit.Magic, init.Extension >> 16);
        Assert.Equal(0x0102, init.Protocol);
    }

    [Fact]
    public void ClientInit_MadeFromTheConfiguration_CarriesItsProtocol()
    {
        var config = TestConfig.Client(0);

        var init = new ClientInit(config.Protocol, new ClientInfo(config, "studio", "box", Guid.Empty), config.AuthorisationCode);

        Assert.Equal(ClientInit.Magic, init.Extension >> 16);
        Assert.Equal(config.Protocol, init.Protocol);
    }

    [Fact]
    public async Task ClientInit_DoesNotCarryTheProtocolInItsPayload()
    {
        var withProtocol = await FrameOfAsync(new ClientInit(5, new ClientInfo(), [1]));
        var withoutProtocol = await FrameOfAsync(new ClientInit(0, new ClientInfo(), [1]));

        Assert.Equal(withoutProtocol[Message.HeaderSize..], withProtocol[Message.HeaderSize..]);
    }

    [Fact]
    public async Task ProofChallange_SurvivesSendAndRead()
    {
        var sent = new ProofChallange([1, 2, 3, 4], [5, 6, 7, 8]);

        var received = await TestConnection.RoundTripAsync<ProofChallange>(sent);

        Assert.Equal(MessageType.ClientProof, received.Type);
        Assert.Equal(sent.Proof, received.Proof);
        Assert.Equal(sent.Challenge, received.Challenge);
    }

    [Fact]
    public async Task PayloadMessage_SendsItsBytesAsTheyAre()
    {
        var frame = await FrameOfAsync(TestConnection.Raw(MessageType.AcceptProof, 1, [0xC1, 0x00, 0xFF]));

        Assert.Equal([0xC1, 0x00, 0xFF], frame[Message.HeaderSize..]);
    }

    [Fact]
    public void PayloadMessage_PacksItsHeaderIntoTheFrame()
    {
        var message = new PayloadMessage(MessageType.AcceptProof, 3, 0x01020304);

        Assert.Equal(Message.HeaderSize + 3, message.Frame().Length);
        Assert.Equal([(byte)MessageType.AcceptProof, 0x01, 0x02, 0x03, 0x04, 0x00, 0x03], message.Frame()[..Message.HeaderSize].ToArray());
        Assert.Equal(3, message.Payload.Length);
    }

    [Fact]
    public void PayloadMessage_FromHeader_TakesTypeExtensionAndSize()
    {
        byte[] header = [(byte)MessageType.AcceptProof, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06];

        var message = new PayloadMessage(header);

        Assert.Equal(MessageType.AcceptProof, message.Type);
        Assert.Equal(0x01020304u, message.Extension);
        Assert.Equal(0x0506, message.Size);
        Assert.Equal(0x0506, message.Payload.Length);
    }

    [Fact]
    public void PayloadMessage_FromTooShortHeader_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => new PayloadMessage(new byte[Message.HeaderSize - 1]));
    }

    [Fact]
    public void AcceptInit_IsARandomChallengeOfTheGivenSize()
    {
        var first = MessageFactory.AcceptInit(32);
        var second = MessageFactory.AcceptInit(32);

        Assert.Equal(MessageType.AcceptInit, first.Type);
        Assert.Equal(32, first.Size);
        Assert.NotEqual(first.Payload.ToArray(), second.Payload.ToArray());
    }

    [Fact]
    public void AcceptProof_CarriesTheProofOfTheChallenge()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var certHash = RandomNumberGenerator.GetBytes(32);
        var challenge = RandomNumberGenerator.GetBytes(32);

        var proof = MessageFactory.AcceptProof(32, secret, certHash, challenge);

        Assert.Equal(MessageType.AcceptProof, proof.Type);
        Assert.True(TestConnection.IsValidProof(proof.Payload.Span, secret, certHash, challenge));
    }

    [Fact]
    public async Task PlainMessage_HasNoPayload()
    {
        var frame = await FrameOfAsync(new Message(MessageType.Heartbeat, 3));

        Assert.Equal(Message.HeaderSize, frame.Length);
    }

    [Fact]
    public void Error_CarriesItsCodeInTheExtension()
    {
        var error = MessageFactory.Error(ErrorCode.InvalidInitMagic);

        Assert.Equal(MessageType.Error, error.Type);
        Assert.Equal(412u, error.Extension);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0xC1 })]
    [InlineData(new byte[] { 0xC0 })]
    [InlineData(new byte[] { 0x92, 0xA1, 0x41 })]
    public void MalformedPayload_IsADeserialisationError(byte[] payload)
    {
        var message = TestConnection.Raw(MessageType.ClientInit, 0, payload);

        var error = Assert.Throws<ProtocolException>(() => TestConnection.Decode<ClientInit>(message));

        Assert.Equal(ErrorCode.DeserialisationError, error.Code);
    }

    [Fact]
    public void Unpack_TakesTheExtensionFromTheHeader()
    {
        var packed = MessagePackSerializer.Serialize(new ProofChallange([1], [2]));
        var message = TestConnection.Raw(MessageType.ClientProof, 77, packed);

        Assert.Equal(77u, TestConnection.Decode<ProofChallange>(message).Extension);
    }

    private static Type PayloadTypeOf(MessageType type)
    {
        var attribute = typeof(MessageType).GetField(type.ToString())?.GetCustomAttribute<PayloadAttribute>();
        Assert.NotNull(attribute);
        return attribute.Type;
    }

    private static byte[] FrameOf(PayloadMessage message)
    {
        var frame = new byte[Message.HeaderSize + message.Size];
        frame[0] = (byte)message.Type;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1), message.Extension);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(5), message.Size);
        message.Payload.Span.CopyTo(frame.AsSpan(Message.HeaderSize));
        return frame;
    }

    private static async Task<byte[]> FrameOfAsync(Message message)
    {
        using var pair = await SocketPair.ConnectAsync();
        using var sender = new TestConnection(pair.Left);
        await sender.SendAsync(message, CancellationToken.None);

        var header = await pair.ReceiveAsync(Message.HeaderSize);
        var payload = await pair.ReceiveAsync(BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(5)));
        return [.. header, .. payload];
    }
}
