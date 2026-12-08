using System.Globalization;
using System.Text.Json;
using Heico.Core.Common;
using MessagePack;

namespace Heico.Core.Protocol.Messages;

[MessagePackObject]
public sealed class ModelInfo
{
    private static readonly string[] Units = ["M", "B", "T"];

    [SerializationConstructor]
    public ModelInfo()
    {
    }

    public ModelInfo(JsonElement model)
    {
        var meta = model.Property("meta");
        Id = model.ReadString("id");
        Aliases = model.ReadStrings("aliases");
        ContextSize = meta.ReadInt("n_ctx");
        TrainContextSize = meta.ReadInt("n_ctx_train");
        Parameters = meta.ReadLong("n_params");
        Quantization = meta.ReadString("ftype");
    }

    [Key(1)] public string Id { get; set; } = string.Empty;

    [Key(2)] public string[] Aliases { get; set; } = [];

    [Key(3)] public int ContextSize { get; set; }

    [Key(4)] public int TrainContextSize { get; set; }

    [Key(5)] public long Parameters { get; set; }

    [Key(6)] public string Quantization { get; set; } = string.Empty;

    public static string FormatParameters(long count)
    {
        if (count < 1_000_000)
            return count.ToString(CultureInfo.InvariantCulture);

        var value = count / 1_000_000.0;
        var unit = 0;
        while (Round(value) >= 1000 && unit < Units.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        return Round(value).ToString("0.#", CultureInfo.InvariantCulture) + Units[unit];
    }

    public override string ToString()
    {
        var text = Id;
        if (Parameters > 0)
            text += " " + FormatParameters(Parameters);
        if (Quantization.Length > 0)
            text += " " + Quantization;
        return $"{text} ctx {ContextSize}";
    }

    private static double Round(double value)
    {
        return Math.Round(value, value < 100 ? 1 : 0, MidpointRounding.AwayFromZero);
    }
}
