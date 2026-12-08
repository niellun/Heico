using Heico.Core.Logging;
using MessagePack;

namespace Heico.Core.Protocol;

public sealed class PayloadMessage : Message
{
    public PayloadMessage(MessageType type, ushort size, uint extension = 0) : base(type, size, extension)
    {
        _payload = new byte[HeaderSize + Size];
        WriteHeader(_payload);
    }

    public PayloadMessage(ReadOnlySpan<byte> header) : base(header)
    {
        _payload = new byte[HeaderSize + Size];
    }

    public override ReadOnlyMemory<byte> Frame()
    {
        return _payload;
    }

    public T Unpack<T>(MessageType type, ErrorCode code = ErrorCode.InvalidType) where T : PackMesssage
    {
        if (Type != type)
        {
            Log.Info("Message type missmatch > expected {0} get {1}", type, Type);
            throw new ProtocolException(code);
        }
        
        try
        {
            var result = MessagePackSerializer.Deserialize<T>(Payload, PackMesssage.PackOptions);
            result.Extension = Extension;
            return result;
        }
        catch (Exception e)
        {
            Log.Info("Can't unpack message {0} > {1}", Type, e.Message);
            throw new ProtocolException(ErrorCode.DeserialisationError);
        }
    }

    public Memory<byte> Payload => _payload.AsMemory(HeaderSize);

    private readonly byte[] _payload;
}