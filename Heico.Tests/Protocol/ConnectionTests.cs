using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;

namespace Heico.Tests.Protocol;

public sealed class ConnectionTests : IAsyncLifetime
{
    private SocketPair _pair = null!;
    private TestConnection _sender = null!;
    private TestConnection _receiver = null!;

    public async Task InitializeAsync()
    {
        _pair = await SocketPair.ConnectAsync();
        _sender = new TestConnection(_pair.Left);
        _receiver = new TestConnection(_pair.Right);
    }

    public Task DisposeAsync()
    {
        _sender.Dispose();
        _receiver.Dispose();
        _pair.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task PayloadMessage_SurvivesSendAndRead()
    {
        await _sender.SendRawAsync(MessageType.AcceptInit, 5, [1, 2, 3], CancellationToken.None);

        var received = await _receiver.ReadMessageAsync(CancellationToken.None);

        Assert.Equal(MessageType.AcceptInit, received.Type);
        Assert.Equal(5u, received.Extension);
        Assert.Equal(3, received.Size);
        Assert.Equal([1, 2, 3], received.Payload.ToArray());
    }

    [Fact]
    public async Task Send_ProducesTypeThenExtensionThenSizeThenPayload()
    {
        var data = new byte[258];
        data[0] = 0xAA;
        data[257] = 0xBB;

        await _sender.SendRawAsync(MessageType.AcceptProof, 0x01020304, data, CancellationToken.None);
        var written = await _pair.ReceiveAsync(Message.HeaderSize + data.Length);

        Assert.Equal([(byte)MessageType.AcceptProof, 0x01, 0x02, 0x03, 0x04, 0x01, 0x02], written[..Message.HeaderSize]);
        Assert.Equal(data, written[Message.HeaderSize..]);
    }

    [Fact]
    public async Task MessageWithoutPayload_IsJustTheHeader()
    {
        await _sender.SendAsync(new Message(MessageType.Heartbeat, 0x0A0B0C0D), CancellationToken.None);
        await _sender.SendAsync(new Message(MessageType.Heartbeat), CancellationToken.None);

        var written = await _pair.ReceiveAsync(2 * Message.HeaderSize);

        Assert.Equal([(byte)MessageType.Heartbeat, 0x0A, 0x0B, 0x0C, 0x0D, 0, 0], written[..Message.HeaderSize]);
        Assert.Equal([(byte)MessageType.Heartbeat, 0, 0, 0, 0, 0, 0], written[Message.HeaderSize..]);
    }

    [Fact]
    public async Task PackedMessage_SizeInTheHeaderIsItsPayload()
    {
        var init = new ClientInit(1, new ClientInfo { Name = "studio" }, [1, 2, 3]);

        await _sender.SendAsync(init, CancellationToken.None);
        var received = await _receiver.ReadMessageAsync(CancellationToken.None);

        Assert.Equal(MessageType.ClientInit, received.Type);
        Assert.Equal(init.Extension, received.Extension);
        Assert.True(received.Size > 0);
        Assert.Equal("studio", TestConnection.Decode<ClientInit>(received).Client.Name);
    }

    [Fact]
    public async Task PayloadMessage_SentAsMessage_IsSentAsItIs()
    {
        Message message = TestConnection.Raw(MessageType.AcceptInit, 1, [7, 8]);

        await _sender.SendAsync(message, CancellationToken.None);

        Assert.Equal([(byte)MessageType.AcceptInit, 0, 0, 0, 1, 0, 2, 7, 8], await _pair.ReceiveAsync(Message.HeaderSize + 2));
    }

    [Fact]
    public async Task LargestPayload_SurvivesSendAndRead()
    {
        var data = new byte[ushort.MaxValue];
        Random.Shared.NextBytes(data);

        var sending = _sender.SendRawAsync(MessageType.AcceptProof, 1, data, CancellationToken.None);
        var received = await _receiver.ReadMessageAsync(CancellationToken.None);
        await sending;

        Assert.Equal(data, received.Payload.ToArray());
    }

    [Fact]
    public async Task SeveralMessages_AreReadInOrder()
    {
        await _sender.SendAsync(new Message(MessageType.Heartbeat), CancellationToken.None);
        await _sender.SendRawAsync(MessageType.AcceptProof, 0, [9], CancellationToken.None);
        await _sender.SendAsync(new Message(MessageType.Heartbeat, 7), CancellationToken.None);

        await _receiver.ExpectAsync(MessageType.Heartbeat, CancellationToken.None);
        Assert.Equal([9], (await _receiver.ExpectAsync(MessageType.AcceptProof, CancellationToken.None)).Payload.ToArray());
        Assert.Equal(7u, (await _receiver.ExpectAsync(MessageType.Heartbeat, CancellationToken.None)).Extension);
    }

    [Fact]
    public async Task MessageArrivingByteByByte_IsReassembled()
    {
        byte[] frame = [(byte)MessageType.AcceptProof, 0, 0, 0, 0, 0, 4, 10, 20, 30, 40];

        var reading = _receiver.ReadMessageAsync(CancellationToken.None);
        foreach (var value in frame)
        {
            await _pair.SendAsync([value]);
            await Task.Delay(5);
        }

        Assert.Equal([10, 20, 30, 40], (await reading).Payload.ToArray());
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { (byte)MessageType.Heartbeat, 0, 0 })]
    [InlineData(new byte[] { (byte)MessageType.AcceptProof, 0, 0, 0, 0, 0, 4, 1, 2 })]
    public async Task ConnectionClosed_Throws(byte[] received)
    {
        await _pair.SendAsync(received);
        _sender.Dispose();

        await Assert.ThrowsAsync<EndOfStreamException>(() => _receiver.ReadMessageAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Dispose_ClosesTheSocket()
    {
        _sender.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _pair.Left.Send(new byte[1]));
        await Assert.ThrowsAsync<EndOfStreamException>(() => _receiver.ReadMessageAsync(CancellationToken.None));
    }

    [Fact]
    public async Task UnknownMessageType_IsReadAsItIs()
    {
        await _pair.SendAsync([0xEE, 0, 0, 0, 3, 0, 1, 42]);

        var received = await _receiver.ReadMessageAsync(CancellationToken.None);

        Assert.Equal((MessageType)0xEE, received.Type);
        Assert.Equal(3u, received.Extension);
        Assert.Equal([42], received.Payload.ToArray());
    }

    [Fact]
    public async Task ErrorMessage_IsTheCodeInTheExtensionAndNoPayload()
    {
        await _sender.SendAsync(MessageFactory.Error(ErrorCode.ServerBusy), CancellationToken.None);

        Assert.Equal([(byte)MessageType.Error, 0x00, 0x00, 0x01, 0xF7, 0x00, 0x00], await _pair.ReceiveAsync(Message.HeaderSize));
    }

    [Fact]
    public async Task ReadError_GivesTheCode()
    {
        await _sender.SendAsync(MessageFactory.Error(ErrorCode.ServerBusy), CancellationToken.None);

        Assert.Equal(ErrorCode.ServerBusy, await _receiver.ReadErrorAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(new byte[] { 0x00, 0x00, 0x03, 0xE7 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF })]
    [InlineData(new byte[] { 0x00, 0x01, 0x01, 0xF7 })]
    public async Task ErrorWithAnUnknownCode_IsUnknown(byte[] extension)
    {
        await _pair.SendAsync([(byte)MessageType.Error, .. extension, 0x00, 0x00]);

        Assert.Equal(ErrorCode.Unknown, await _receiver.ReadErrorAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadHeader_GivesTypeExtensionAndSizeAndAnEmptyPayloadOfThatSize()
    {
        await _sender.SendRawAsync(MessageType.AcceptInit, 9, [5, 6], CancellationToken.None);

        var header = await _receiver.ReadHeaderAsync(CancellationToken.None);

        Assert.Equal(MessageType.AcceptInit, header.Type);
        Assert.Equal(9u, header.Extension);
        Assert.Equal(2, header.Size);
        Assert.Equal([0, 0], header.Payload.ToArray());
    }

    [Fact]
    public async Task ReadPayload_FillsTheMessageFromTheHeader()
    {
        await _sender.SendRawAsync(MessageType.AcceptInit, 0, [5, 6], CancellationToken.None);
        await _sender.SendAsync(new Message(MessageType.Heartbeat), CancellationToken.None);

        var message = await _receiver.ReadHeaderAsync(CancellationToken.None);
        await _receiver.ReadPayloadAsync(message, CancellationToken.None);

        Assert.Equal([5, 6], message.Payload.ToArray());
        await _receiver.ExpectAsync(MessageType.Heartbeat, CancellationToken.None);
    }

    [Fact]
    public async Task CancelledRead_Throws()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _receiver.ReadMessageAsync(cancel.Token));
    }

    [Fact]
    public async Task ManySendersAtOnce_NeverMixTheirMessages()
    {
        var senders = new Task[20];
        for (var i = 0; i < senders.Length; i++)
        {
            var sender = (byte)i;
            senders[i] = Task.Run(async () =>
            {
                for (var n = 0; n < 200; n++)
                {
                    if (n % 10 == 0)
                    {
                        await _sender.SendAsync(new ClientInit(sender, new ClientInfo { Name = new string('x', n) }, [sender]), CancellationToken.None);
                        continue;
                    }

                    var data = new byte[1 + n];
                    Array.Fill(data, sender);
                    await _sender.SendRawAsync(MessageType.AcceptProof, sender, data, CancellationToken.None);
                }
            });
        }

        for (var messages = 0; messages < senders.Length * 200; messages++)
        {
            var received = await _receiver.ReadMessageAsync(CancellationToken.None);

            if (received.Type == MessageType.ClientInit)
            {
                var init = TestConnection.Decode<ClientInit>(received);
                Assert.Equal([(byte)init.Protocol], init.Code);
                continue;
            }

            Assert.Equal(MessageType.AcceptProof, received.Type);
            Assert.All(received.Payload.ToArray(), value => Assert.Equal((byte)received.Extension, value));
        }

        await Task.WhenAll(senders);
    }
}
