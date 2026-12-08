using MessagePack;

namespace Heico.Core.Protocol.Messages;

[MessagePackObject]
public sealed class ClientInfo
{
    [SerializationConstructor]
    public ClientInfo()
    {
    }

    public ClientInfo(Configuration conf, string name, string type, Guid id)
    {
        VersionMajor = conf.Version.Major;
        VersionMinor = conf.Version.Minor;
        Name = name;
        Type = type;
        Machine = conf.MachineId;
        Id = id;
    }

    [Key(1)] public int VersionMajor { get; set; }

    [Key(2)] public int VersionMinor { get; set; }

    [Key(3)] public string Name { get; set; } = string.Empty;

    [Key(4)] public string Type { get; set; } = string.Empty;

    [Key(5)] public string Machine { get; set; } = string.Empty;

    [Key(6)] public Guid Id { get; set; }

    public override string ToString()
    {
        return $"{Name} ({Type}) v{VersionMajor}.{VersionMinor} {First8(Machine)} id:{First8(Id.ToString())}";
    }

    private static string First8(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "<null>";
        return text.Length <= 8 ? text : (text[..8] + "...");
    }
}
