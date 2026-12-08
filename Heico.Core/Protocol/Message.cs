using System.Buffers.Binary;
using MessagePack;

namespace Heico.Core.Protocol;

public class Message
{
    public const byte HeaderSize = 7;

    public Message(MessageType type, uint extension = 0)
    {
        Type = type;
        Extension = extension;
        Size = 0;
    }

    protected Message(MessageType type, ushort size, uint extension)
    {
        Type = type;        
        Extension = extension;
        Size = size;
    }

    protected Message(ReadOnlySpan<byte> header)
    {
        Type = (MessageType)header[0];
        Extension = ReadExtension(header);
        Size = ReadSize(header);
    }

    public virtual ReadOnlyMemory<byte> Frame()
    {
        var result = new byte[HeaderSize];
        WriteHeader(result);
        return result;
    }

    protected void WriteHeader(Span<byte> payload)
    {
        payload[0] = (byte)Type;
        BinaryPrimitives.WriteUInt32BigEndian(payload[1..], Extension);
        BinaryPrimitives.WriteUInt16BigEndian(payload[5..], Size);
    }
    
    protected static uint ReadExtension(ReadOnlySpan<byte> header)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(header[1..]);
    }

    protected static ushort ReadSize(ReadOnlySpan<byte> header)
    {
        return BinaryPrimitives.ReadUInt16BigEndian(header[5..]);
    }
    
    [IgnoreMember] public MessageType Type { get; }
    
    [IgnoreMember] public ushort Size { get; protected set; }

    [IgnoreMember] public uint Extension { get; set; }
}