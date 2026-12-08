using MessagePack;

namespace Heico.Core.Protocol.Messages;

[MessagePackObject]
public sealed class ClientInit : PackMesssage
{
    public const ushort Magic = 0x4845;

    [SerializationConstructor]
    public ClientInit() : base(MessageType.ClientInit)
    {
    }

    public ClientInit(uint protocol, ClientInfo client, byte[] code)
        : base(MessageType.ClientInit, ((uint)Magic << 16) | protocol)
    {
        Client = client;
        Code = code;
    }

    public ClientInit(uint protocol, Configuration conf, string name, string type, Guid id, byte[] code) 
        : this(protocol, new ClientInfo(conf, name, type, id), code)
    {
    }

    [IgnoreMember] public ushort Protocol => (ushort)(Extension & 0xFFFF);

    [Key(1)] public ClientInfo Client { get; set; } = new();

    [Key(2)] public byte[] Code { get; set; } = [];

    public override string ToString()
    {
        return $"v{Protocol} {Client} code:{CodeString()}";
    }

    private string CodeString()
    {
        if (Code == null || Code.Length == 0)
            return "<null>";
        if (Code.Length <= 8)
            return Convert.ToHexString(Code);
        return $"{Convert.ToHexString(Code, 0, 4)}..{Convert.ToHexString(Code, Code.Length - 4, 4)}";
    }
}