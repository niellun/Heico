using System.Buffers;
using System.Runtime.InteropServices;
using MessagePack;

namespace Heico.Core.Protocol;

public abstract class PackMesssage : Message
{
    protected PackMesssage(MessageType type, uint extension = 0) : base(type, extension)
    {
    }

    public override ReadOnlyMemory<byte> Frame()
    {
        var writer = new ArrayBufferWriter<byte>();
        writer.GetSpan(HeaderSize);
        writer.Advance(HeaderSize);
        MessagePackSerializer.Serialize(GetType(), writer, this, PackOptions);
        var size = writer.WrittenCount - HeaderSize;
        if (size > ushort.MaxValue)
            throw new InvalidOperationException($"{Type} payload is {size} bytes but the limit is {ushort.MaxValue}");
        Size = (ushort)size;
        var frame = MemoryMarshal.AsMemory(writer.WrittenMemory);
        WriteHeader(frame.Span);
        return frame;
    }

    public static readonly MessagePackSerializerOptions PackOptions =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);
}